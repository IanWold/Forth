import * as assert from "node:assert/strict";
import * as vscode from "vscode";

export async function run(): Promise<void> {
    const folder = vscode.workspace.workspaceFolders?.[0]?.uri;

    assert.ok(folder, "VS Code should open the test workspace.");

    await reportsDiagnostics(vscode.Uri.joinPath(folder, "rainfall.fth"));
    await hovers(vscode.Uri.joinPath(folder, "rainfall.fth"));
    await colors(vscode.Uri.joinPath(folder, "rainfall.fth"));
    await opensPackageSource(vscode.Uri.joinPath(folder, "drawing.fth"));
    await marksNonStandardWords(vscode.Uri.joinPath(folder, "drawing.fth"));
    await runs(vscode.Uri.joinPath(folder, "greet.fth"), "iansForth.runFile", "Run greet.fth");
    await runs(vscode.Uri.joinPath(folder, "greet-tests.fth"), "iansForth.testFile", "Test greet-tests.fth");
    await sends(": STATUS ( -- n )\n  3 ;\nSTATUS (BYE)");
}

async function reportsDiagnostics(uri: vscode.Uri): Promise<void> {
    const reported = waitFor<vscode.Diagnostic[]>(resolve => vscode.languages.onDidChangeDiagnostics(event => {
        const diagnostics = vscode.languages.getDiagnostics(uri);

        if (event.uris.some(changed => changed.toString() === uri.toString()) && diagnostics.length > 0) {
            resolve(diagnostics);
        }
    }));

    await vscode.window.showTextDocument(await vscode.workspace.openTextDocument(uri));

    const diagnostics = await reported;

    assert.equal((await vscode.workspace.openTextDocument(uri)).languageId, "forth");
    assert.deepEqual(
        diagnostics.map(diagnostic => [diagnostic.range.start.line, diagnostic.range.start.character, diagnostic.severity, diagnostic.message, diagnostic.code, diagnostic.source]),
        [
            [1, 29, vscode.DiagnosticSeverity.Error, "INCHS: Unable to recognize word.", -13, "ians-forth"],
            [2, 0, vscode.DiagnosticSeverity.Warning, "AVERAGE says ( mm1 mm2 -- mm ) but leaves 2 items.", "stack-comment", "ians-forth"],
        ],
    );
}

async function hovers(uri: vscode.Uri): Promise<void> {
    const found = await vscode.commands.executeCommand<vscode.Hover[]>("vscode.executeHoverProvider", uri, new vscode.Position(0, 3));
    const text = found.flatMap(hover => hover.contents.map(content => content instanceof vscode.MarkdownString ? content.value : String(content))).join("\n");

    assert.match(text, /: INCHES \( mm -- in \)/);
}

async function colors(uri: vscode.Uri): Promise<void> {
    const legend = await vscode.commands.executeCommand<vscode.SemanticTokensLegend>("vscode.provideDocumentSemanticTokensLegend", uri);
    const tokens = await vscode.commands.executeCommand<vscode.SemanticTokens>("vscode.provideDocumentSemanticTokens", uri);

    assert.deepEqual(legend.tokenTypes, ["keyword", "function", "type", "number", "string", "comment"]);
    assert.deepEqual(legend.tokenModifiers, ["declaration", "defaultLibrary"]);
    assert.deepEqual([...tokens.data.slice(0, 10)], [0, 0, 1, 1, 2, 0, 2, 6, 2, 1]);
}

async function opensPackageSource(uri: vscode.Uri): Promise<void> {
    await vscode.window.showTextDocument(await vscode.workspace.openTextDocument(uri));

    const found = await vscode.commands.executeCommand<(vscode.Location | vscode.LocationLink)[]>("vscode.executeDefinitionProvider", uri, new vscode.Position(1, 5));
    const target = found.map(location => "targetUri" in location ? location.targetUri : location.uri)[0];

    assert.ok(target, "Going to FORWARD's definition should find it.");
    assert.equal(target.toString(), "ians-forth:/turtle/turtle.fth");

    const source = await vscode.workspace.openTextDocument(target);

    assert.equal(source.languageId, "forth");
    assert.match(source.getText(), /^: FORWARD \( n -- \)/m);
}

async function marksNonStandardWords(uri: vscode.Uri): Promise<void> {
    const settings = vscode.workspace.getConfiguration("iansForth");
    const marked = diagnosed(uri, diagnostics => diagnostics.length > 0);

    await settings.update("markNonStandardWords", true, vscode.ConfigurationTarget.Global);

    assert.deepEqual(
        (await marked).map(diagnostic => [diagnostic.range.start.line, diagnostic.range.start.character, diagnostic.severity, diagnostic.message, diagnostic.code]),
        [
            [0, 0, vscode.DiagnosticSeverity.Information, "REQUIRE turtle loads the turtle package, which isn't part of the Forth 2012 standard.", "non-standard"],
            [1, 4, vscode.DiagnosticSeverity.Information, "FORWARD is in the turtle package, and isn't part of the Forth 2012 standard.", "non-standard"],
            [1, 16, vscode.DiagnosticSeverity.Information, "RIGHT is in the turtle package, and isn't part of the Forth 2012 standard.", "non-standard"],
        ],
    );

    const cleared = diagnosed(uri, diagnostics => diagnostics.length === 0);

    await settings.update("markNonStandardWords", false, vscode.ConfigurationTarget.Global);
    await cleared;
}

async function runs(uri: vscode.Uri, command: string, name: string): Promise<void> {
    const ended = waitFor<number | undefined>(resolve => vscode.tasks.onDidEndTaskProcess(event => {
        if (event.execution.task.name === name) {
            resolve(event.exitCode);
        }
    }));

    await vscode.window.showTextDocument(await vscode.workspace.openTextDocument(uri));
    await vscode.commands.executeCommand(command);

    assert.equal(await ended, 0, `${name} should exit with status 0.`);
}

async function sends(code: string): Promise<void> {
    const closed = waitFor<number | undefined>(resolve => vscode.window.onDidCloseTerminal(terminal => {
        if (terminal.name === "Ian's Forth") {
            resolve(terminal.exitStatus?.code);
        }
    }));
    const editor = await vscode.window.showTextDocument(await vscode.workspace.openTextDocument({ language: "forth", content: code }));

    editor.selection = new vscode.Selection(0, 0, editor.document.lineCount, 0);
    await vscode.commands.executeCommand("iansForth.sendSelection");

    assert.equal(await closed, 3, "The prompt should run what it was sent, and leave with the status it gave (BYE).");
}

function diagnosed(uri: vscode.Uri, done: (diagnostics: vscode.Diagnostic[]) => boolean): Promise<vscode.Diagnostic[]> {
    return waitFor<vscode.Diagnostic[]>(resolve => vscode.languages.onDidChangeDiagnostics(event => {
        const diagnostics = vscode.languages.getDiagnostics(uri);

        if (event.uris.some(changed => changed.toString() === uri.toString()) && done(diagnostics)) {
            resolve(diagnostics);
        }
    }));
}

function waitFor<T>(listen: (resolve: (value: T) => void) => vscode.Disposable): Promise<T> {
    return new Promise((resolve, reject) => {
        const timer = setTimeout(() => {
            subscription.dispose();
            reject(new Error("Timed out waiting for VS Code."));
        }, 30_000);
        const subscription = listen(value => {
            clearTimeout(timer);
            subscription.dispose();
            resolve(value);
        });
    });
}
