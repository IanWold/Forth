If you're used to a language where any variable can hold any kind of number, the first thing to know is that Ian's Forth keeps numbers on three stacks, one for each kind. Whole numbers are cells on the data stack, 64 bits each, and arithmetic on them wraps around past the largest rather than failing, as it does in C. Floating-point numbers are IEEE's 64-bit doubles, on a stack of their own, which is why a word that takes one has `F:` in its stack comment, and a number goes there when it's written with an exponent, as `1.5E` is. Big integers, of up to 16,777,215 bits, are on a third, marked `B:`, for numbers that don't fit in a cell, such as the ones that cryptography works with.

[Numbers](Language.md#numbers) and [Arithmetic](Language.md#arithmetic) in the language reference have the exact rules, such as what `1.5` means without an exponent.

## Floating point

[Values and Memory](Values.md#floating-point-numbers) shows how to write a floating-point number, do arithmetic with it and keep it in a variable. `F.` prints one with up to 15 significant digits, which is what `PRECISION` leaves, and leaves off the zeros at the end, so a whole number prints with just its point. `SET-PRECISION` changes the number of digits, from 1 to 17, for everything printed after it, though the numbers themselves keep every digit, so put it back when you're done:

```forth
2E 3E F/ F.  \ 0.666666666666667
PRECISION  4 SET-PRECISION  2E 3E F/ F.  SET-PRECISION  \ 0.6667
```

`FS.` prints a number in scientific notation, with one digit before the point, and `FE.` in engineering notation, where the exponent is a multiple of 3, so it reads as thousands or millionths:

```forth
12345E FS.  12345E FE.  0.00012E FE.  \ 1.2345E4 12.345E3 120.E-6
```

Most decimal fractions can't be written exactly in binary, so a sum of them is often a tiny bit away from the number you'd expect, and `F=` finds the two different. `F~` compares them with a tolerance instead. A positive third number is the biggest difference that still counts as equal, and a negative one is a fraction of the numbers' size, which suits numbers whose size you don't know ahead of time:

```forth
0.1E 0.2E F+ 0.3E F= .  \ 0
0.1E 0.2E F+ 0.3E 1E-9 F~ .  \ -1
100E 101E -0.01E F~ .  \ -1
```

The other comparisons are `F<`, `F>`, `F<=`, `F>=` and `F<>`, and `F0=`, `F0<`, `F0>`, `F0<=`, `F0>=` and `F0<>` compare a number with zero. They take their numbers from the floating-point stack and leave the flag on the data stack, where `IF` looks for it. NaN, which an impossible calculation leaves, isn't equal to anything, not even itself.

`F>S` moves a number to the data stack and drops its fraction, which rounds it toward zero. To round it another way, round it while it's still a floating-point number: `FLOOR` rounds down, `CEIL` up, `FTRUNC` toward zero, and `FROUND` to the nearest whole number, with a half going to the even one, so that rounding a lot of halves doesn't push a total up:

```forth
-2.5E FLOOR F.  -2.5E CEIL F.  -2.5E FTRUNC F.  -2.5E FROUND F.  \ -3. -2. -2. -2.
2.5E FROUND F.  3.5E FROUND F>S .  \ 2. 4
```

A number too big for a cell can't be moved, so `F>S` throws -11:

```forth
1E30 F>S  \ F>S: Requires a value in the range of a cell.
```

The mistake you're most likely to make is leaving out the exponent. `1.5` is a double-cell number on the data stack, as [Numbers](Language.md#numbers) explains, so a word that wants a floating-point number finds the floating-point stack empty:

```forth
1.5 F.  \ F.: Requires 1 value on the float stack.
```

The usual functions are there: `FSQRT`, `F**` for a power, `FEXP`, `FLN`, `FLOG`, and `FALOG`, which raises 10 to a power, then `FSIN`, `FCOS`, `FTAN`, `FSINCOS`, `FASIN`, `FACOS`, `FATAN` and `FATAN2`, which work in radians, and the hyperbolic `FSINH`, `FCOSH`, `FTANH`, `FASINH`, `FACOSH` and `FATANH`. `HYPOT` and `FATAN2` turn a point that's 3 across and 4 up into its distance and its angle. `DEGREES` turns the angle from radians into degrees, and `FLITERAL` works out how many degrees there are in a radian once, as `DEGREES` is compiled, rather than every time it runs:

```forth
: DEGREES ( F: radians -- degrees )  [ 180E PI F/ ] FLITERAL F* ;
3E 4E HYPOT F.  4E 3E FATAN2 DEGREES F.  \ 5. 53.130102354156
```

`FEXPM1` and `FLNP1` are for numbers close to 0, where working out `FEXP` and then subtracting 1 loses most of the digits:

```forth
1E-10 FEXPM1 FS.  1E-10 FEXP 1E F- FS.  \ 1.00000000005E-10 1.00000008274037E-10
```

The floating-point stack has its own `FDUP`, `FDROP`, `FSWAP`, `FOVER` and `FROT`, and `FDEPTH` counts the numbers on it. `FCONSTANT`, `FVARIABLE` and `FVALUE` name floating-point numbers as `CONSTANT`, `VARIABLE` and `VALUE` name cells, and `F@` and `F!` read and write one in memory. `FABS`, `FNEGATE`, `FMIN` and `FMAX` work as `ABS`, `NEGATE`, `MIN` and `MAX` do.

A floating-point number takes one cell of memory, as everything else does, so `FLOATS` and `FLOAT+` step through an array of them as `CELLS` and `CELL+` do, `FFIELD:` adds one to a structure, and `FALIGN` and `FALIGNED` leave the address as it is. `SF!` and `DF!` store a number as C's 32-bit `float` or 64-bit `double` would hold it, so `SF@` gets back only about 7 significant digits, and `SFLOATS`, `SFLOAT+`, `SFALIGN`, `SFALIGNED` and `SFFIELD:`, and `DFLOATS`, `DFLOAT+`, `DFALIGN`, `DFALIGNED` and `DFFIELD:`, are there for programs written for Forths where the sizes differ.

## Bits

`AND`, `OR`, `XOR` and `INVERT` work on each of a cell's 64 bits, so one number can hold a set of flags, one in each bit. `BIN.` prints a number in binary and `HEX.` in hexadecimal, each with its prefix, and `DEC.` in decimal, whatever `BASE` holds, so you don't have to change `BASE` and change it back:

```forth
1 CONSTANT CHEESE  2 CONSTANT OLIVES  4 CONSTANT PEPPERS
CHEESE PEPPERS OR  DUP BIN.  \ %101
DUP OLIVES AND 0<> .  \ 0
PEPPERS INVERT AND BIN.  \ %1
```

`POPCOUNT` counts the bits that are 1, so it says how many flags are set. `CTZ` counts the 0s below the lowest 1, which is the place of the lowest flag, and `CLZ` the 0s above the highest, so 64 less that is how many bits a number needs:

```forth
CHEESE OLIVES PEPPERS OR OR POPCOUNT .  \ 3
PEPPERS CTZ .  255 CLZ 64 SWAP - .  \ 2 8
```

`LSHIFT` and `RSHIFT` move the bits left or right and fill in with 0s, so `RSHIFT` treats a number as unsigned. `ARSHIFT` fills in with copies of the top bit, so a negative number stays negative, as `2/` does for one place. `ROL` and `ROR` rotate the bits, putting the ones that fall off one end back in at the other, as hashes and checksums do:

```forth
1 4 LSHIFT .  -16 2 RSHIFT HEX.  -16 2 ARSHIFT .  \ 16 $3FFFFFFFFFFFFFFC -4
$8000000000000001 1 ROL HEX.  \ $3
```

A shift can be from 0 to 63 places, and any other throws -24, where C would leave the result undefined:

```forth
1 64 LSHIFT  \ LSHIFT: Requires a shift from 0 to 63.
```

`BYTE-SWAP` reverses the 8 bytes of a number, which turns one written most significant byte first into one written least significant first, though [Numbers in bytes](Encodings.md#numbers-in-bytes) reads a number from bytes in either order directly:

```forth
$0102030405060708 BYTE-SWAP HEX.  \ $807060504030201
```

A number with its top bit set is negative to `<`, `>` and `.`, but a very large number to `U<`, `U>` and `U.`, which treat it as unsigned:

```forth
-1 5 U> .  -1 5 > .  \ -1 0
```

`U.R` prints a number as unsigned at the right of a column, as `.R` does for a signed one.

## Random numbers

`RANDOM` leaves a random number from 0 up to the number it's given, not including it, so `6 RANDOM 1+` rolls a die. `RND` leaves any number that fits in a cell, `FRANDOM` a floating-point number from 0 up to 1, and `SHUFFLE` puts the cells of an array, or a vector's items, in a random order. They all come from one generator, which starts from a different seed each time Ian's Forth runs. Setting the seed with `SEED!` makes the numbers come out the same each time, so a test can say what it expects:

```forth
: ROLL-DIE ( -- n )  6 RANDOM 1+ ;
42 SEED!  ROLL-DIE . ROLL-DIE . ROLL-DIE .  \ 5 1 2
42 SEED!  ROLL-DIE . ROLL-DIE . ROLL-DIE .  \ 5 1 2
```

`FNORMAL` leaves a number from the normal distribution, where about two in three are from -1 to 1. Multiplying and adding gives another spread and middle, such as people's heights in centimeters:

```forth
: HEIGHT ( F: -- cm )  FNORMAL 8E F* 170E F+ ;
42 SEED!  HEIGHT F.  \ 173.317758003452
```

Someone who sees a few of these numbers can work out the next ones, so they're for games, simulations and tests. A token, a key or anything else that has to be hard to guess comes from `RANDOM-BYTES`, as [Random bytes and UUIDs](Secrets.md#random-bytes-and-uuids) shows.

## Big integers

Big integers can have millions of digits, so they hold the numbers that cryptography works with, and any whole number too big for a cell. They have a stack of their own, and `BIG` puts the number after it there, even inside a definition. Their words are named for the cell words, with a `B` in front, so `B+`, `B-`, `B*` and `B.` do arithmetic and print, and `BDUP`, `BDROP`, `BSWAP`, `BOVER` and `BROT` move them on their stack, where `BDEPTH` counts them. The Fibonacci numbers grow too fast for a cell after the 92nd, but not for a big integer:

```forth
: FIB ( n -- ) ( B: -- fib )  BIG 0 BIG 1  0 ?DO  BSWAP BOVER B+  LOOP  BDROP ;
10 FIB B.  100 FIB B.  \ 55 354224848179261915075
```

`>BIG` moves a number from the data stack to the big-integer stack, and `BIG>` moves one back. A big integer that doesn't fit in a cell can't be moved, so `BIG>` throws -11:

```forth
BIG 2 64 B** BIG>  \ BIG>: Requires a big integer that fits in a cell.
```

`B>S` writes one as a string instead, which is short-lived, and `S>B?` reads one from a string, with a flag that says whether it was a number. When it wasn't, it leaves 0 on the big-integer stack, so the stack is the same shape either way:

```forth
1000 FIB B>S NIP .  \ 209
S" 12x" S>B? . B.  \ 0 0
```

`B/` rounds toward zero, as `/` does, so `BMOD`'s remainder has the sign of the number divided, and both throw -10 for a division by zero. `BNEGATE`, `BABS`, `BGCD`, `BSQRT`, which rounds down, and `B**` for a power are there too, as are `BAND`, `BOR`, `BXOR`, `BINVERT`, `BLSHIFT` and `BRSHIFT` for the bits. `B=`, `B<` and `B0=` compare them and leave the flag on the data stack:

```forth
BIG 12 BIG 18 BGCD B.  BIG 1000 BSQRT B.  BIG -7 BIG 2 B/ B.  \ 6 31 -3
BIG 1 100 BLSHIFT  BIG 2 100 B**  B= .  \ -1
```

A big integer can be up to 16,777,215 bits, which is about 5 million digits, and a result bigger than that throws -11:

```forth
BIG 10 10000000 B**  \ B**: Requires a result of at most 16777215 bits.
```

## Encrypting with RSA

RSA, which signs and encrypts with a pair of keys, makes its public key from two primes, `P` and `Q`. `BPRIME?` checks that they're prime:

```forth
: P ( B: -- p )  BIG 18446744073709551629 ;
: Q ( B: -- q )  BIG 36893488147419103363 ;
P BPRIME? .  Q BPRIME? .  \ -1 -1
```

The public key is their product and 65537, so anyone can encrypt a message as a number, with `B**MOD`. The private key is the inverse of 65537 modulo the product of one less than each prime, which `BMODINV` works out. Without the primes, that takes factoring the product, which is too slow when the primes are large enough:

```forth
: RSA-ENCRYPT ( B: m -- c )  BIG 65537  P Q B*  B**MOD ;
: RSA-DECRYPT ( B: c -- m )  BIG 65537  P BIG 1 B-  Q BIG 1 B-  B*  BMODINV  P Q B*  B**MOD ;
S" hi!" BYTES>B RSA-ENCRYPT BDUP B.  \ 17688157007817331728407339277961230624
RSA-DECRYPT B>BYTES TYPE  \ hi!
```

`BYTES>B` turns the message's bytes into a number, and `B>BYTES` turns the number back. Real keys come from random primes of 1,024 bits or more, which `RANDOM-BYTES`, `BYTES>B` and `BPRIME?` can find, and real messages are padded before they're encrypted, so this shows how RSA works rather than keeping secrets.
