namespace Forth;

internal static partial class Words {
    private static WordSet ProjectWords() => new("Project files", "PROJECT") {
        ["PROJECT", """
            ( -- )

            Replaces the first word list in the search order with the PROJECT word list, which holds the words that a project file uses.

                ALSO PROJECT ORDER
                \ Search order: PROJECT FORTH
                \ Compilation: FORTH

            A project file is a file called project.fth, in the folder that holds a program and its packages folder.
            It says which packages the program uses and where ians-forth --get finds them, which program ians-forth --build makes and which files it puts inside, and which version of Ian's Forth the program needs.
            Ian's Forth reads it with only the PROJECT word list and the comment words, \ and (, in the search order, so it can't run any other code.
            ians-forth --check project.fth checks a project file by the same rules, without running anything or fetching any package.

            It throws exception -50 if the search order is empty.

            PROJECT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DEPENDS, MAIN, OUTPUT, EMBED, IANS-FORTH, REQUIRE
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "PROJECT"))),

        ["DEPENDS", """
            ( "name" "url" "tag" -- )

            Says, in a project file, that the program uses a package, and where ians-forth --get finds it: the package's name, the git repository it comes from, and the tag of the version to use.

                DEPENDS markdown https://github.com/someone/markdown-forth v1.2.0

            The program loads the package by its name, with REQUIRE markdown, so a name has only lowercase letters, digits and hyphens.
            The name is only this project's name for the package: --get puts it in a folder named for its repository, such as packages/github.com/someone/markdown-forth, so two packages can use the same name for different repositories.
            The repository's URL can start with https:// or ssh://, be an ssh address such as git@github.com:someone/markdown-forth, or be a folder on this computer, relative to project.fth.
            The tag is a version, such as v1.2.0 or v2.0.0-beta.1.

            When packages need different versions of another package, --get uses the newest version that any of them asks for, and stops if they ask for different major versions, or for different minor versions before 1.0.
            A project file has one DEPENDS line for each package.
            It throws exception -24 if the name or the tag isn't one of those, or if another DEPENDS line has the same name.

            DEPENDS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROJECT, IANS-FORTH, MAIN, REQUIRE
            """
        ] =
            Project.Directive("DEPENDS"),

        ["MAIN", """
            ( "file" -- )

            Names, in a project file, the file that starts the program, so that ians-forth --build with no other arguments makes a program from it.

                MAIN server.fth

            The file's name is relative to the folder that holds project.fth.
            In a package's project file, it names the file that REQUIRE loads for the package, which is otherwise the package's name followed by .fth.
            It throws exception -24 if the project file already has a MAIN line.

            MAIN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OUTPUT, EMBED, PROJECT, DEPENDS
            """
        ] =
            Project.Directive("MAIN"),

        ["OUTPUT", """
            ( "name" -- )

            Names, in a project file, the program that ians-forth --build makes.

                OUTPUT server

            The name is relative to the folder that holds project.fth.
            Without OUTPUT, the program is named after MAIN's file, without .fth.
            On Windows, --build puts .exe on the end of the name if it isn't there already, so OUTPUT server makes server.exe.
            It throws exception -24 if the project file already has an OUTPUT line.

            OUTPUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MAIN, PROJECT
            """
        ] =
            Project.Directive("OUTPUT"),

        ["EMBED", """
            ( "pattern" -- )

            Names, in a project file, data files that ians-forth --build puts inside the program it makes, as well as its .fth files.

                EMBED templates/*.html
                EMBED words.txt

            The pattern is relative to the folder that holds MAIN's file, and works as GLOB's patterns do, so templates/** would take everything in the templates folder and the folders inside it.
            A pattern that matches a folder takes all the files in it as well, apart from names that start with a dot.
            A project file can have as many EMBED lines as it needs, and --embed PATTERN after ians-forth --build adds more.
            The build stops if a pattern matches no files, or reaches outside MAIN's folder.

            The program reads the files through the paths that PROGRAM-PATH gives, which lead inside the program once it's built, and to the files beside its main file before that.

            A package's own project.fth can have EMBED lines too, with patterns relative to the package's folder, and --build puts those files inside every program that carries the package, where PACKAGE-PATH finds them.

            EMBED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROGRAM-PATH, PACKAGE-PATH, MAIN, GLOB, PROJECT
            """
        ] =
            Project.Directive("EMBED"),

        ["IANS-FORTH", """
            ( "version" -- )

            Names, in a project file, the oldest version of Ian's Forth that the program or package works with.

                IANS-FORTH 0.9.0

            ians-forth --get, --get --check and --build stop when the project or one of its packages needs a newer version than the one running.
            REQUIRE throws exception -277 before it runs a package that needs a newer version.
            ians-forth --check reports a project that needs a newer version at its IANS-FORTH line.
            Running a file, as ians-forth main.fth does, checks only the packages that it loads, and not the project's own IANS-FORTH.
            ians-forth --version prints the version that's running, and one built without a version counts as newer than every release.
            It throws exception -24 if the version isn't one such as 0.9.0, or if the project file already has an IANS-FORTH line.

            IANS-FORTH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROJECT, DEPENDS, REQUIRE
            """
        ] =
            Project.Directive("IANS-FORTH"),
    };
}
