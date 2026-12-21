# Security

## Reporting a problem

Please report a security problem in Ian's Forth, its install scripts or its releases privately, rather than in an issue, since issues are public. [Report it on GitHub](https://github.com/IanWold/Forth/security/advisories/new), which uses GitHub's private vulnerability reporting and is also the **Report a vulnerability** button on the repository's Security tab. Only you and the maintainer can see the report.

The most useful report says what you found and how to reproduce it, with the smallest program or input that shows it, the output of `ians-forth --version`, and your operating system.

## What happens next

Ian's Forth has one maintainer, so this promises only what one person can keep. You'll get a reply. Once the problem is confirmed, the next release fixes it, and that release's notes say what was fixed.

## Which releases get fixes

Before version 1.0, only the latest release gets fixes, so upgrading is how you get one. From 1.0, the latest minor version of the current major version gets them.

## What's a security problem

A program runs with your authority, and so does every package it loads, so a program that does harm with that authority isn't a problem in Ian's Forth, which has no sandbox. [Design Principles](Docs/Design.md#code-runs-with-your-authority) says what Ian's Forth does promise, such as that `ians-forth --get` never runs a package's code, and that the install scripts never install a download that doesn't match its release's checksums. Breaking one of those promises is a security problem.
