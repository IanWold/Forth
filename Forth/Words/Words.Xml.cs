namespace Forth;

internal static partial class Words {
    private static WordSet XmlWords() => new("XML", "XML") {
        ["XML", """
            ( -- )

            Replaces the first word list in the search order with the XML word list, which holds the words that read XML.
            Use it after ALSO, so the words in FORTH can still be found:

                ALSO XML ORDER
                \ Search order: XML FORTH
                \ Compilation: FORTH

            PREVIOUS takes the XML word list out of the search order again.
            HELP explains the words in it even when it isn't in the search order.

            It throws exception -50 if the search order is empty.

            XML isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>XML, JSON, ALSO, PREVIOUS, VOCABULARY
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "XML"))),

        ["S>XML", """
            ( addr u -- xml )

            Reads the XML text in the string, and leaves a handle to what it read.
            The words that read XML take a path to an element or an attribute, and the handle on top of it:

                S" <book lang='en'><title>Dune</title><year>1965</year></book>" S>XML VALUE DOC
                S" title" DOC XML$@ TYPE  \ Dune
                S" @lang" DOC XML$@ TYPE  \ en

            A path starts inside the outermost element, and goes from the outside in, with a dot before each element's name except at the start.
            A name on its own is the first element with that name, an index in brackets picks one of them, counting from 0, and * stands for an element with any name.
            An attribute comes last, after .@, or after @ at the start, and the empty path is the outermost element itself.
            A name with a dot in it goes in brackets and double quotes, as in ["maven.compiler.source"].

                S" <list><item>a</item><item>b</item><note>c</note></list>" S>XML VALUE TODO
                S" item[1]" TODO XML$@ TYPE  \ b
                S" *[2]" TODO XML$@ TYPE  \ c

            FORMAT can put an index in a path, to go through the elements with one name:

                : .ITEMS ( -- )  S" item" TODO XML-COUNT 0 ?DO  I S" item[%d]" FORMAT TODO XML$@ TYPE SPACE  LOOP ;
                .ITEMS  \ a b

            A prefix is part of a name, as in atom:link, and namespaces are otherwise left out, so the elements in a default namespace have plain names.
            The handle works like a table's, and the XML is kept outside Forth's memory.
            To read XML from a file, read the file into a string with SLURP-FILE first.

            It skips the DOCTYPE, comments and processing instructions, and reads CDATA as text.
            It turns the five entities that XML defines, such as &amp;, and character references, such as &#233;, into the characters they stand for.
            It leaves other entities as they're written, such as &nbsp;, because only a DOCTYPE can define them, so a document can't make it read other files or fill memory.
            It reads elements nested up to 1,000 deep, with up to 10,000 attributes on each, so a document made to cause trouble fails quickly rather than taking minutes.
            It throws exception -280 if the text isn't well-formed XML, or goes past those limits, with a message that gives the line and column of the problem.

            S>XML is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: XML$@, XML?, XML-COUNT, XML-NAME@, S>JSON, SLURP-FILE, FREE
            """,
            Lifetime.Caller("The handle", "FREE")
        ] =
            Region((state, address, length) => {
                if (Xml.Parse(ReadText(state, address, length), out var root) is Error error) {
                    return error;
                }

                state.Stack.Push(state.Memory.Hand(new Xml(root!)));

                return Result.Ok;
            }),
        ["S>XML-EXECUTE", """
            ( i*x addr u xt -- j*x )

            Reads the XML text in the string, as S>XML does, runs the word with the execution token xt with the handle on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x xml -- j*x ).

                : .TITLE ( xml -- )  S" title" ROT XML$@ TYPE ;
                S" <book><title>Dune</title></book>" ' .TITLE S>XML-EXECUTE  \ Dune

            S>XML-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>XML, XML$@, SCOPE-EXECUTE
            """,
            Lifetime.Lent("XML", "freed")
        ] =
            Scoped("S>XML", Releasing("S>XML-EXECUTE", "FREE"), ior: false),

        ["XML$@", """
            ( addr u xml -- addr2 u2 )

            Leaves the text of the element, or the value of the attribute, at the path addr u in the XML.

                S" <p>Hello, <b>world</b>!</p>" S>XML VALUE DOC
                S" " DOC XML$@ TYPE  \ Hello, world!
                S" b" DOC XML$@ TYPE  \ world

            The text of an element is all the text inside it, from the elements inside it too, as it's written.
            That includes spaces and line breaks around the elements inside it, so TRIM is useful on it.
            Entities and character references are already turned into the characters they stand for, and lines end with a line feed, even if the text has carriage returns.

            It throws exception -282 if there's nothing at the path, and -281 if the path isn't written the way S>XML explains.

            XML$@ is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: XML?, XML-COUNT, XML-NAME@, S>XML, TRIM
            """,
            Lifetime.ShortLived()
        ] =
            XmlReading(3, (state, xml, path) => {
                if (xml.Find(path, out var value, out _) is Error error) {
                    return error;
                }

                if (state.Transient(value is XmlElement element ? element.Text() : (string)value, out var address, out var length) is Error full) {
                    return full;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["XML?", """
            ( addr u xml -- flag )

            Leaves true if the XML has an element or an attribute at the path addr u, or false if it doesn't.

                S" <user><name>Ada</name><email/></user>" S>XML VALUE DOC
                S" email" DOC XML? .  \ -1
                S" phone" DOC XML? .  \ 0
                S" name.@id" DOC XML? .  \ 0

            An element with nothing in it is there, so XML? leaves true for it, and XML$@ leaves an empty string.
            It throws exception -281 if the path isn't written the way S>XML explains.

            XML? is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: XML$@, XML-COUNT, S>XML
            """
        ] =
            XmlReading(3, (state, xml, path) => {
                var result = xml.Find(path, out _, out _);

                if (result is Error { Code: not Errors.XmlNotFound } error) {
                    return error;
                }

                state.Stack.Push(Flag(result is Ok));

                return Result.Ok;
            }),

        ["XML-COUNT", """
            ( addr u xml -- u2 )

            Leaves how many elements the path addr u leads to in the XML: every element with the name that the path ends with, unless an index picks one of them.

                S" <cart><item>pen</item><item>ink</item><note/></cart>" S>XML VALUE DOC
                S" item" DOC XML-COUNT .  \ 2
                S" *" DOC XML-COUNT .  \ 3

            The empty path is the outermost element, so it leaves 1, and a path that ends with an index leaves 1.
            It throws exception -282 if there's nothing at the path, as XML$@ does, so XML? checks first when there might be no such element:

                S" box" DOC XML? .  \ 0

            It throws exception -12 if the path ends with an attribute, and -281 if the path isn't written the way S>XML explains.

            XML-COUNT is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: XML-NAME@, XML$@, XML?, S>XML
            """
        ] =
            XmlReading(3, (state, xml, path) => {
                var result = xml.Find(path, out _, out var count);

                if (count < 0) {
                    return new Error(Errors.TypeMismatch, $"Requires a path to elements, not to the attribute {path}.");
                }

                if (result is Error error) {
                    return error;
                }

                state.Stack.Push(count);

                return Result.Ok;
            }),

        ["XML-NAME@", """
            ( n addr u xml -- addr2 u2 )

            Leaves the name of element n inside the element at the path addr u in the XML, counting from 0 in the order they're written.

                S" <point><x>3</x><y>4</y></point>" S>XML VALUE DOC
                1 S" " DOC XML-NAME@ TYPE  \ y

            With XML-COUNT and *, it goes through elements whose names you don't know:

                : .FIELDS ( -- )  S" *" DOC XML-COUNT 0 ?DO  I S" " DOC XML-NAME@ TYPE ." =" I S" *[%d]" FORMAT DOC XML$@ TYPE SPACE  LOOP ;
                .FIELDS  \ x=3 y=4


            It throws exception -24 if there's no element n inside the element, and -12 if the path ends with an attribute.
            It throws -282 if there's nothing at the path, and -281 if the path isn't written the way S>XML explains.

            XML-NAME@ is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: XML-COUNT, XML$@, JSON-KEY@, S>XML
            """,
            Lifetime.ShortLived()
        ] =
            XmlReading(4, (state, xml, path) => {
                var n = state.Stack.Pop();

                if (xml.Find(path, out var value, out _) is Error error) {
                    return error;
                }

                if (value is not XmlElement element) {
                    return new Error(Errors.TypeMismatch, $"Requires {path} to be an element, not an attribute.");
                }

                var count = element.Count("*");

                if (count == 0) {
                    return Errors.Argument($"Requires {Xml.Where(path)} to have an element inside it.");
                }

                if ((ulong)n >= (ulong)count) {
                    return Errors.Argument($"Requires an index from 0 to {count - 1}.");
                }

                var index = 0L;

                foreach (var child in element.Children!) {
                    if (child is XmlElement inner && index++ == n) {
                        if (state.Transient(inner.Name, out var address, out var length) is Error full) {
                            return full;
                        }

                        state.Stack.Push(address, length);
                        break;
                    }
                }

                return Result.Ok;
            }),
    };

    [Inline]
    private static Word XmlReading(int depth, Func<State, Xml, string, Result> action) => new(state => {
        if (state.Stack.Count < depth) {
            return Errors.Underflow(depth);
        }

        var handle = state.Stack.Pop();
        var valid = TryPopRegion(state, out var address, out var length);

        if (!state.Memory.TryGetHandle<Xml>(handle, out var xml)) {
            return new Error(Errors.InvalidHandle, "Requires XML from S>XML.");
        }

        if (!valid) {
            return Errors.Range();
        }

        return action(state, xml, ReadText(state, address, length).ToString());
    });
}
