Ian's Forth keeps numbers on three stacks, one for each kind. Whole numbers are cells on the data stack, 64 bits each, and arithmetic on them wraps around past the largest rather than failing, as it does in C. Floating-point numbers are IEEE's 64-bit doubles, on a stack of their own, which is why a word that takes one has `F:` in its stack comment, and a number goes there when it's written with an exponent, as `1.5E` is. Big integers, of up to 16,777,215 bits, are on a third, marked `B:`, for numbers that don't fit in a cell, such as the ones that cryptography works with.

[Numbers](Language.md#numbers) and [Arithmetic](Language.md#arithmetic) in the language reference have the exact rules, such as what `1.5` means without an exponent.

## Big integers

Big integers can have millions of digits, so they hold the numbers that cryptography works with. They have a stack of their own, and `BIG` puts the number after it there, even inside a definition. RSA, which signs and encrypts with a pair of keys, makes its public key from two primes, `P` and `Q`. `BPRIME?` checks that they're prime:

```forth
: P ( B: -- p )  BIG 18446744073709551629 ;
: Q ( B: -- q )  BIG 36893488147419103363 ;
P BPRIME? .  Q BPRIME? .  \ -1 -1
```

The public key is their product and 65537, so anyone can encrypt a message as a number, with `B**MOD`. The private key is the inverse of 65537 modulo the product of one less than each prime, which `BMODINV` works out. Without the primes, that takes factoring the product, which is too slow when the primes are large enough:

```forth
: ENCRYPT ( B: m -- c )  BIG 65537  P Q B*  B**MOD ;
: DECRYPT ( B: c -- m )  BIG 65537  P BIG 1 B-  Q BIG 1 B-  B*  BMODINV  P Q B*  B**MOD ;
S" hi!" BYTES>B ENCRYPT BDUP B.  \ 17688157007817331728407339277961230624
DECRYPT B>BYTES TYPE  \ hi!
```

`BYTES>B` turns the message's bytes into a number, and `B>BYTES` turns the number back. Real keys come from random primes of 1,024 bits or more, which `RANDOM-BYTES`, `BYTES>B` and `BPRIME?` can find, and real messages are padded before they're encrypted, so this shows how RSA works rather than keeping secrets.
