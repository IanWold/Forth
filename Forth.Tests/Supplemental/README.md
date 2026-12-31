# Supplemental tests

One file from the standard's test suite can't pass here as it is, so this folder has a copy adapted to Ian's Forth. `dotnet test` leaves the original out of the standard's floating-point tests. It runs the copy as `Supplemental`, in the ordinary suite and in the formatted one.

## fpio-test.4th

The copy is of `src/fp/fpio-test.4th` in [forth-standard-test-suite](https://github.com/Forth-Standard/forth-standard-test-suite), at commit 4c87e5659c5b79bd7a6664daa56603df080c6f9b. The file last changed there in commit c5b548683f56fa9344029e988948e6ea4f798254, on 2015-08-07.

It checks how numbers are read. Each test stores a number with `SF!` and `DF!`, and compares the bits with the IEEE 754 single and double patterns it expects. The original reads those bits a byte at a time, so it needs an address unit of 8 bits. Its notes name the IEEE 754 formats and the rounding it needs, but not that. An address unit here is a whole 64-bit cell, and `C@` reads all of it. So the original's words see only the lowest byte of each pattern, and 67 of its 69 checks of the bits fail. The two that pass are for zero, whose bits are all 0.

The copy changes only the lines from `SYSTEM_PREC` to just before `!r`. Everything else is the original's, from its copyright notice to its tests, with the same numbers and the same expected patterns.

`L@` reads a single-precision pattern. `SF!` stores its 32 bits in the low half of one cell, so `L@` fetches the cell and keeps its low 32 bits. The original builds the pattern from the low bytes of four addresses.

`2L@` reads a double-precision pattern. `DF!` stores all 64 bits in one cell, so `2L@` fetches the cell and leaves its upper and lower 32 bits. That's the order the original's `2L@` leaves them in, from eight addresses.

`r4` and `r8` are `1 SFLOATS` and `1 DFLOATS` long, room for one number each. The original allots 4 and 8 bytes, which are 4 and 8 cells here.

`SYSTEM_PREC` is `DOUBLE_PREC`, since floating-point numbers here are IEEE 754 doubles. The original takes it from `1 FLOATS`, which it treats as a size in bytes. Here that's 1, which is neither 4 nor 8. The original only reaches the double-precision tests because 1 isn't more than 8 either. The copy runs the same 110 tests. The single-precision rounding tests stay in it, as in the original, but they're for systems with 32-bit floating-point numbers.

The byte words the copy no longer needs are gone: `B!`, `B@`, `BYTES`, `b@+`, `b@-`, `BE-L@`, `LE-L@`, `lDF@` and `uDF@`. So is the test of byte order that chose between them. It stores hex 1234 at `PAD` and reads it back with `B@`. Here that gives the cell's lowest 8 bits, so it always picks the little-endian words.

Ian's Forth warns that the stack comment of `!r` names an address that it doesn't take. That comment is the original's, and the copy keeps it.

## Keeping the copy up to date

`SupplementalTests` checks that every line of code outside the changed lines still matches the original, ignoring `\` comments and spacing. If a new revision of the submodule changes that code, the test fails until the copy is brought up to date, along with the commit above. Its other two tests show that the suite's harness fails the copy when an expected pattern is wrong, and when the file stops before its end without an error.
