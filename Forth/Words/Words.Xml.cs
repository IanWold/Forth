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
            To read XML from a file, read the file into a string with SLURP-FILE first, or read it as it goes with EACH-XML-ELEMENT or EACH-XML-EVENT when it's too big for a string.

            It skips the DOCTYPE, comments and processing instructions, and reads CDATA as text.
            It turns the five entities that XML defines, such as &amp;, and character references, such as &#233;, into the characters they stand for.
            It leaves other entities as they're written, such as &nbsp;, because only a DOCTYPE can define them, so a document can't make it read other files or fill memory.
            It reads elements nested up to 1,000 deep, with up to 10,000 attributes on each, so a document made to cause trouble fails quickly rather than taking minutes.
            It throws exception -280 if the text isn't well-formed XML, or goes past those limits, with a message that gives the line and column of the problem.

            S>XML is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: XML$@, XML?, XML-COUNT, XML-NAME@, EACH-XML-ELEMENT, S>JSON, SLURP-FILE, FREE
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

        ["EACH-XML-EVENT", """
            ( fileid xt -- )

            Reads the rest of an open file as XML, and runs the word with the execution token xt on each start tag, each run of text and each end tag in turn, so it reads a document too big for S>XML as it goes.
            The file id fileid comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.
            The word takes ( addr u xml n -- ), where n is XML-START, XML-TEXT or XML-END.
            For XML-START and XML-END, addr u is the element's name, and for XML-TEXT it's the text, with entities and character references turned into the characters they stand for, CDATA joined to the text around it, and each line break a line feed.
            xml is the element that starts or ends, or that the text is in, and XML$@ and XML? read its attributes, though it holds nothing of what's inside the element.

            This prints the station of each reading:

                S\" <readings>\n  <reading station=\"north\"><temp>4.5</temp></reading>\n  <reading station=\"harbor\"><temp>7.0</temp></reading>\n</readings>\n" S" readings.xml" SPIT-FILE
                : .STATION ( addr u xml n -- )  XML-START = IF  >R S" reading" COMPARE 0= IF  S" @station" R@ XML$@ TYPE SPACE  THEN  R> DROP  ELSE  DROP 2DROP  THEN ;
                S" readings.xml" R/O OPEN-FILE THROW VALUE READINGS
                READINGS ' .STATION EACH-XML-EVENT  \ north harbor
                READINGS CLOSE-FILE THROW

            Text that's only spaces and line breaks, as between the elements of an indented document, comes through as it is.
            An empty element such as <wind/> gives a start and an end, and the declaration, the DOCTYPE, comments and processing instructions are skipped, as S>XML skips them.
            Copy the string with SAVE-MEM or $! if you need it for longer.

            It checks the XML as S>XML does, with the same limits, but reads it as it goes, so it runs the word on everything before a problem further on, and then throws.
            A program that has to know the whole document is sound before it acts on any of it can run EACH-XML-EVENT once to check, and again to act.
            It reads the characters that fileid gives, so for XML written in UTF-8, open a file without BIN, and put OPEN-TEXT over a pipe or a socket.
            TIMEOUT-EXECUTE and Ctrl+C stop it partway through a big document.
            It throws exception -280 if the text isn't well-formed XML, with the line and column, -39 if the file ends partway through the XML, and -59 if a tag, or what's between two tags, is longer than a string can hold.
            It throws exception -37 if it can't read the file.

            EACH-XML-EVENT is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-XML-ELEMENT, XML-START, XML-TEXT, XML-END, S>XML, EACH-LINE
            """,
            Lifetime.Lent(("string", "lasts until the word ends"), ("handle", "is freed once the word has run for the element's XML-END")),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var token = stateStack.Pop();
                var id = stateStack.Pop();

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                var memory = state.Memory;
                var handles = new List<long>();
                var buffer = memory.Allocate(Job.TransientSize);

                try {
                    return ReadingXml(state, id, source => {
                        var tokens = new XmlTokenizer(source);

                        while (tokens.TryNext(out var kind)) {
                            if (kind == XmlToken.Done) {
                                return Result.Ok;
                            }

                            if (kind == XmlToken.Start) {
                                handles.Add(memory.Attach(new Xml(new XmlElement(tokens.Name) { Attributes = tokens.Attributes })));
                            }

                            stateStack.Push(buffer, memory.Store(buffer, kind == XmlToken.Text ? tokens.Text : tokens.Name));
                            stateStack.Push(handles[^1], (long)kind);

                            var result = visit.Call(state);

                            if (kind == XmlToken.End) {
                                memory.TryFree(handles[^1]);
                                handles.RemoveAt(handles.Count - 1);
                            }

                            if (result is not Ok) {
                                return result;
                            }

                            if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                                return interrupted;
                            }
                        }

                        return tokens.Problem!;
                    });
                }
                finally {
                    foreach (var handle in handles) {
                        memory.TryFree(handle);
                    }

                    memory.TryFree(buffer);
                }
            }),

        ["EACH-XML-ELEMENT", """
            ( addr u fileid xt -- )

            Reads the rest of an open file as XML, and runs the word with the execution token xt on each element at the path addr u, as soon as the element ends, so it reads a document too big for S>XML an element at a time.
            The file id fileid comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.
            The word takes ( xml -- ), a handle to the element that XML$@ and the other XML words read as they read one from S>XML, with paths that start inside the element.

            This prints the temperature of each reading:

                S\" <readings>\n  <reading station=\"north\"><temp>4.5</temp></reading>\n  <reading station=\"harbor\"><temp>7.0</temp></reading>\n</readings>\n" S" readings.xml" SPIT-FILE
                : .TEMP ( xml -- )  S" temp" ROT XML$@ TYPE SPACE ;
                S" readings.xml" R/O OPEN-FILE THROW VALUE READINGS
                S" reading" READINGS ' .TEMP EACH-XML-ELEMENT  \ 4.5 7.0
                READINGS CLOSE-FILE THROW

            The path is written as S>XML explains, without indexes or attributes: it starts inside the outermost element, has a dot before each element's name except at the start, and * stands for an element with any name.
            The empty path is the outermost element itself, which reads the whole document into memory, as S>XML does.
            Everything outside the elements at the path is checked but not kept, so the memory it takes depends on the biggest of those elements rather than on the whole document.
            Each element at the path can be at most 16,777,216 characters long, counted from its start tag, so one that never ends, such as an outermost element that goes on and on, throws exception -59 instead of filling memory.

            It checks the XML as S>XML does, with the same limits, but reads it as it goes, so it runs the word on every element before a problem further on, and then throws.
            A program that has to know the whole document is sound before it acts on any of it can run EACH-XML-ELEMENT once to check, and again to act.
            It reads the characters that fileid gives, as EACH-XML-EVENT explains, and TIMEOUT-EXECUTE and Ctrl+C stop it partway through a big document.
            It throws exception -281 if the path isn't written that way, -59 for an element at the path that's too long, and -280, -39, -59 and -37 as EACH-XML-EVENT does.

            EACH-XML-ELEMENT is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-XML-EVENT, S>XML, XML$@, XML-COUNT
            """,
            Lifetime.Lent("XML", "freed"),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                var token = stateStack.Pop();
                var id = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                if (Xml.Steps(ReadText(state, address, length), out var steps) is Error bad) {
                    return bad;
                }

                var memory = state.Memory;

                return ReadingXml(state, id, source => {
                    var tokens = new XmlTokenizer(source);
                    var builder = new XmlBuilder();
                    var level = 0;
                    var matched = 0;
                    var begun = 0L;
                    var building = "";

                    while (tokens.TryNext(out var kind)) {
                        if (kind == XmlToken.Done) {
                            return Result.Ok;
                        }

                        if (builder.Building && source.Offset - begun > Memory.Limit) {
                            var (line, column) = XmlTokenizer.Where(source.Text[..source.Start], source.Lines, source.Columns);

                            return new Error(Errors.AllocateFailed, $"Requires each element at the path to be at most {Memory.Limit} characters long, but the {building} element is still open at line {line}, column {column}.");
                        }

                        if (kind == XmlToken.Start) {
                            var step = level == 0 || level <= steps.Count && (steps[level - 1] == "*" || steps[level - 1] == tokens.Name);

                            if (!builder.Building && matched == level && step) {
                                matched = level + 1;
                            }

                            if (!builder.Building && matched == steps.Count + 1 && level == steps.Count) {
                                begun = source.Offset;
                                building = tokens.Name;
                            }

                            if (builder.Building || matched == steps.Count + 1 && level == steps.Count) {
                                builder.Take(kind, tokens);
                            }

                            level++;
                            continue;
                        }

                        if (kind == XmlToken.End) {
                            level--;
                            matched = Math.Min(matched, level);
                        }

                        if (builder.Building && builder.Take(kind, tokens) is { } element) {
                            var handle = memory.Attach(new Xml(element));
                            stateStack.Push(handle);

                            var result = visit.Call(state);
                            memory.TryFree(handle);

                            if (result is not Ok) {
                                return result;
                            }

                            if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                                return interrupted;
                            }
                        }
                    }

                    return tokens.Problem!;
                });
            }),

        ["XML-START", """
            ( -- n )

            Leaves the number that EACH-XML-EVENT gives the word it runs for a start tag, which is 1.

                S" <journal><entry/><entry/></journal>" S>FILE VALUE JOURNAL
                : .STARTS ( addr u xml n -- )  NIP XML-START = IF  TYPE SPACE  ELSE  2DROP  THEN ;
                JOURNAL ' .STARTS EACH-XML-EVENT  \ journal entry entry
                JOURNAL CLOSE-FILE THROW

            An empty element such as <entry/> gives XML-START and then XML-END.

            XML-START is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-XML-EVENT, XML-TEXT, XML-END
            """
        ] =
            Constant((long)XmlToken.Start),

        ["XML-TEXT", """
            ( -- n )

            Leaves the number that EACH-XML-EVENT gives the word it runs for a run of text, which is 2.

                S" <menu>Fish &amp; chips</menu>" S>FILE VALUE MENU
                : .TEXT ( addr u xml n -- )  NIP XML-TEXT = IF  TYPE  ELSE  2DROP  THEN ;
                MENU ' .TEXT EACH-XML-EVENT  \ Fish & chips
                MENU CLOSE-FILE THROW

            A run of text is all the text between two tags, with entities turned into characters and CDATA joined to it, so the word gets it in one piece, however long it is.
            Text that's only spaces and line breaks, as between the elements of an indented document, comes through too, and TRIM leaves an empty string for it.

            XML-TEXT is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-XML-EVENT, XML-START, XML-END, TRIM
            """
        ] =
            Constant((long)XmlToken.Text),

        ["XML-END", """
            ( -- n )

            Leaves the number that EACH-XML-EVENT gives the word it runs for an end tag, which is 3.

                S" <tree><leaf/><branch></branch></tree>" S>FILE VALUE TREE
                : .ENDS ( addr u xml n -- )  NIP XML-END = IF  TYPE SPACE  ELSE  2DROP  THEN ;
                TREE ' .ENDS EACH-XML-EVENT  \ leaf branch tree
                TREE CLOSE-FILE THROW

            The handle that comes with XML-END is the one that came with the element's XML-START, and it's freed when the word finishes.

            XML-END is in the XML word list, so type ALSO XML before using it.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-XML-EVENT, XML-START, XML-TEXT
            """
        ] =
            Constant((long)XmlToken.End),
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

    private static Result ReadingXml(State state, long id, Func<XmlSource, Result> read) {
        if (!state.TryGetFile(id, out var file)) {
            return new Error(Errors.FileError, "Invalid file.");
        }

        try {
            return read(new XmlSource(file, state));
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (InsufficientMemoryException exception) {
            return new Error(Errors.AllocateFailed, exception.Message);
        }
        catch (IOException exception) {
            return new Error(Errors.FileError, $"Unable to read the file: {exception.Message}");
        }
        catch (NotSupportedException) {
            return new Error(Errors.FileError, "Unable to read the file.");
        }
    }
}
