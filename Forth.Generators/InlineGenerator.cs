using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Forth.Generators;

[Generator]
public class InlineGenerator : IIncrementalGenerator {
    private abstract record Call;

    private record Interceptor(string File, string Usings, string Namespace, string Type, string Attribute, string Signature, string Parameters, string Body) : Call;

    private record Skipped(string Helper, string Reason, Location Location) : Call;

    private static readonly DiagnosticDescriptor NotInlined = new(
        id: "FORTH001",
        title: "Call not inlined",
        messageFormat: "This call to {0} isn't inlined, because {1}",
        category: "Performance",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true
    );

    private static readonly SymbolDisplayFormat Qualified =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private const string AggressiveInlining = "[global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]";

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var calls = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is InvocationExpressionSyntax { Expression: IdentifierNameSyntax },
                static (syntax, cancellation) => Inline(syntax, cancellation)
            )
            .Where(static call => call is not null)
            .Select(static (call, _) => call!);

        context.RegisterSourceOutput(calls.Collect(), Emit);
    }

    private static Call? Inline(GeneratorSyntaxContext syntax, CancellationToken cancellation) {
        var invocation = (InvocationExpressionSyntax)syntax.Node;
        var model = syntax.SemanticModel;

        if (model.GetSymbolInfo(invocation, cancellation).Symbol is not IMethodSymbol helper || !helper.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "Forth.InlineAttribute")) {
            return null;
        }

        Skipped Skip(string reason) =>
            new(helper.Name, reason, invocation.GetLocation());

        var type = helper.ContainingType;

        if (helper.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellation) is not MethodDeclarationSyntax declaration || helper.IsGenericMethod || type.TypeKind != TypeKind.Class || type.ContainingType is not null || type.ContainingNamespace.IsGlobalNamespace) {
            return Skip("its helper isn't a method of a class in a namespace");
        }

        var delegates = helper.Parameters.Where(parameter => parameter.Type.TypeKind == TypeKind.Delegate).ToList();
        if (delegates.Count != 1) {
            return Skip("its helper doesn't take exactly one delegate");
        }

        var parameter = delegates[0];
        var invoke = ((INamedTypeSymbol)parameter.Type).DelegateInvokeMethod!;

        if (invoke.Parameters.Any(p => p.RefKind != RefKind.None) || invoke.ReturnsByRef || invoke.ReturnsByRefReadonly) {
            return Skip("its delegate has ref parameters or returns");
        }

        if (invocation.ArgumentList.Arguments.Any(argument => argument.NameColon is not null) || parameter.Ordinal >= invocation.ArgumentList.Arguments.Count) {
            return Skip("it uses named or missing arguments");
        }

        if (!SymbolEqualityComparer.Default.Equals(model.GetEnclosingSymbol(invocation.SpanStart, cancellation)?.ContainingType, type)) {
            return Skip("it's outside its helper's class");
        }

        var argument = invocation.ArgumentList.Arguments[parameter.Ordinal];
        var target = model.GetOperation(argument, cancellation) is IArgumentOperation { Value: IDelegateCreationOperation { Target: var operation } } ? operation : null;

        string[] names;
        string body;

        if (target is IAnonymousFunctionOperation && argument.Expression is LambdaExpressionSyntax lambda) {
            var flow = model.AnalyzeDataFlow(lambda);
            if (flow is not { Succeeded: true } || flow.ReadInside.Concat(flow.WrittenInside).Concat(flow.CapturedInside).Except(flow.VariablesDeclared, SymbolEqualityComparer.Default).Any()) {
                return Skip("its lambda uses variables from outside it");
            }

            if (lambda.AsyncKeyword != default) {
                return Skip("its lambda is async");
            }

            names = lambda switch {
                SimpleLambdaExpressionSyntax simple => [simple.Parameter.Identifier.ValueText],
                ParenthesizedLambdaExpressionSyntax parenthesized => parenthesized.ParameterList.Parameters.Select(p => p.Identifier.ValueText).ToArray(),
                _ => [],
            };

            if (names.Count(name => name == "_") > 1) {
                names = names.Select((name, index) => name == "_" ? $"_{index}" : name).ToArray();
            }

            body = lambda.ExpressionBody is { } expression ? $"=> {expression};" : lambda.Block!.ToString();
        }
        else if (target is IMethodReferenceOperation { Method: { IsStatic: true } method }) {
            names = invoke.Parameters.Select((_, index) => $"p{index}").ToArray();
            body = $"=> {method.ContainingType.ToDisplayString(Qualified)}.{method.Name}({string.Join(", ", names)});";
        }
        else {
            return Skip("its argument isn't a lambda or a static method");
        }

        if (model.GetInterceptableLocation(invocation, cancellation) is not { } location) {
            return Skip("its location can't be intercepted");
        }

        var returns = invoke.ReturnsVoid ? "void" : invoke.ReturnType.ToDisplayString(Qualified);
        var arguments = string.Join(", ", invoke.Parameters.Select((p, index) => $"{p.Type.ToDisplayString(Qualified)} {names[index]}"));
        var function = $"{AggressiveInlining} static {returns} {parameter.Name}({arguments}) {body}";
        var statements = declaration.ExpressionBody is { } arrow
            ? helper.ReturnsVoid ? $"{arrow.Expression};" : $"return {arrow.Expression};"
            : string.Join("\n", declaration.Body!.Statements);
        var parameters = string.Join(", ", helper.Parameters.Select(p => $"{p.Type.ToDisplayString(Qualified)} {(SymbolEqualityComparer.Default.Equals(p, parameter) ? "__inlined" : p.Name)}"));
        var usings = string.Join("\n", Usings(invocation).Concat(Usings(declaration)).Distinct());

        return new Interceptor(
            invocation.SyntaxTree.FilePath,
            usings,
            type.ContainingNamespace.ToDisplayString(),
            $"{(type.IsStatic ? "static " : "")}partial class {type.Name}",
            location.GetInterceptsLocationAttributeSyntax(),
            $"private static {(helper.ReturnsVoid ? "void" : helper.ReturnType.ToDisplayString(Qualified))} {helper.Name}",
            parameters,
            $"{statements}\n{function}"
        );
    }

    private static IEnumerable<string> Usings(SyntaxNode node) =>
        node.SyntaxTree.GetCompilationUnitRoot().Usings.Where(directive => directive.GlobalKeyword == default).Select(directive => directive.ToString());

    private static void Emit(SourceProductionContext output, ImmutableArray<Call> calls) {
        foreach (var skipped in calls.OfType<Skipped>()) {
            output.ReportDiagnostic(Diagnostic.Create(NotInlined, skipped.Location, skipped.Helper, skipped.Reason));
        }

        var count = 0;
        var hints = new HashSet<string>();

        foreach (var file in calls.OfType<Interceptor>().GroupBy(interceptor => interceptor.File)) {
            var source = new StringBuilder("// <auto-generated/>\n#nullable enable\n");

            foreach (var directive in file.SelectMany(interceptor => interceptor.Usings.Split('\n')).Distinct()) {
                source.AppendLine(directive);
            }

            source.AppendLine("""
                namespace System.Runtime.CompilerServices {
                    [global::System.AttributeUsage(global::System.AttributeTargets.Method, AllowMultiple = true)]
                    file class InterceptsLocationAttribute : global::System.Attribute {
                        public InterceptsLocationAttribute(int version, string data) { }
                    }
                }
                """
            );

            foreach (var type in file.GroupBy(interceptor => (interceptor.Namespace, interceptor.Type))) {
                source.AppendLine($"namespace {type.Key.Namespace} {{ {type.Key.Type} {{");

                foreach (var interceptor in type) {
                    source.AppendLine($"{interceptor.Attribute} {interceptor.Signature}_{count++}({interceptor.Parameters}) {{ {interceptor.Body} }}");
                }

                source.AppendLine("} }");
            }

            var name = Path.GetFileNameWithoutExtension(file.Key);
            var hint = $"{name}.Inline.g.cs";

            for (var i = 2; !hints.Add(hint); i++) {
                hint = $"{name}.{i}.Inline.g.cs";
            }

            var tree = CSharpSyntaxTree.ParseText(source.ToString(), CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview), cancellationToken: output.CancellationToken);

            output.AddSource(hint, tree.GetRoot(output.CancellationToken).NormalizeWhitespace(eol: "\n").ToFullString());
        }
    }
}
