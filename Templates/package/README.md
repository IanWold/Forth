# wind

The force on the Beaufort scale of a wind speed, as a package for [Ian's Forth](https://ian.wold.guru/Forth/).

## Starting a package from this template

This repository is a template for packages for Ian's Forth, and `wind` is its example: a package with one word, its help and its tests, and a workflow that tests it on Linux, macOS and Windows. To start a package of your own, choose **Use this template** on GitHub, clone the repository that it makes, and then:

1. Rename `wind.fth` for your package, and change the `MAIN` line and the description at the top of `project.fth` to match.
2. Write your own words in place of `BEAUFORT`, with the first two lines of the file saying what the package is and which words it exports, and write their tests in place of the ones in `tests`.
3. Put your name in `LICENSE`, or choose another license.
4. Rewrite this README for your package, change the first paragraph of `AGENTS.md`, and delete this section.

The [package tutorial](https://ian.wold.guru/Forth/writepackage.html) does all of this for a package that prints Roman numerals, and publishes it.

## What it does

`wind` gives the force on the Beaufort scale of a wind speed in kilometres an hour, from 0 for calm air to 12 for a hurricane, which is how a weather station reports the wind.

## Using it

Add it to your program's `project.fth`, with the version you want:

```forth
DEPENDS wind https://github.com/you/wind-forth v1.0.0
```

Then `ians-forth --get` fetches it into your project's `packages` folder, and `REQUIRE wind` loads it:

```forth
REQUIRE wind
30 BEAUFORT .  \ 5
```

Once it's loaded, `HELP BEAUFORT` explains the word. The [Packages guide](https://ian.wold.guru/Forth/packages.html) says more about getting packages and choosing their versions.

## Developing it

You'll need [Ian's Forth](https://ian.wold.guru/Forth/install.html) 0.12.0 or later. From this folder, these run the tests, check the tests and the files they load without running anything, and check that the files are laid out by Ian's Forth's conventions:

```sh
ians-forth --test tests/*.fth
ians-forth --check tests/*.fth
ians-forth --format --check
```

The workflow in `.github/workflows/test.yml` runs them on Linux, macOS and Windows with the latest release of Ian's Forth. It runs on every push to main and every pull request, and once a week, so a new release of Ian's Forth that breaks the package shows up even when nothing here has changed.

It also runs `ians-forth --get --check`, which matters once the package uses other packages. When you add a `DEPENDS` line to `project.fth`, run `ians-forth --get`, and commit the `packages` folder and `project.lock` that it writes, as a program does, so the tests run with exactly the versions that `project.lock` names.

`ians-forth --words wind --markdown > REFERENCE.md` writes the package's words and their help as a Markdown page, laid out like the reference for Ian's Forth's own words. Commit it beside this README, and write it again whenever the help changes.

## License

`wind` is released under the MIT license, which is in `LICENSE`.
