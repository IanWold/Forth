Some values have to be hard to guess, such as a session's token, a key made from a password, or the code that an authenticator app shows, and this guide shows you how to make them. Encrypting and signing need more than that, and come from the `crypto` package at the end.

## Random bytes and UUIDs

`RND` and `RANDOM` are quick and repeatable, which suits games and tests, but someone who sees a few of their numbers can work out the rest. `RANDOM-BYTES` gets bytes from the operating system's secure generator instead, for anything that has to be hard to guess, such as a token in a link that resets a password:

```forth
32 RANDOM-BYTES >BASE64URL NIP .  \ 43
```

`UUID` makes a random name that nothing else will have. `UUID7` makes one that starts with the time, so they sort in the order they were made, which keeps a database's index tidy when they're its keys. Both write it as text, and `S>UUID?` reads that text back as the 16 bytes that a binary format or a database's key keeps, with a flag that says whether it was a UUID:

```forth
S" 0190a4f2-7c1e-7a3b-9d44-5e6f7a8b9c0d" S>UUID? .  >BASE64 TYPE  \ -1 AZCk8nweejudRF5veoucDQ==
S" 0190a4f2" S>UUID? . 2DROP  \ 0
```

## Passwords

Your program shouldn't store passwords, only a key made from each one. If you're writing a new program, use `PASSWORD-HASH` from the `crypto` package below, which uses Argon2id. `PBKDF2-SHA256` is built in for the formats and systems that already keep keys made with PBKDF2. It makes a key from a password and a salt, which is a few random bytes kept with the key, and takes many rounds, so that someone who gets the keys can't try passwords quickly. To check a password, make its key again and compare the keys with `DIGEST?`, which takes as long however much of them matches:

```forth
600000 CONSTANT ROUNDS
CREATE SALT 16 CHARS ALLOT  CREATE STORED-KEY 32 CHARS ALLOT
16 RANDOM-BYTES SALT SWAP MOVE
S" correct horse" SALT 16 ROUNDS PBKDF2-SHA256 STORED-KEY SWAP MOVE
: PASSWORD? ( addr u -- flag )  SALT 16 ROUNDS PBKDF2-SHA256 STORED-KEY 32 DIGEST? ;
S" correct horse" PASSWORD? .  \ -1
S" Correct horse" PASSWORD? .  \ 0
```

The 600,000 rounds, which OWASP recommends, take about a quarter of a second on a recent x64 laptop, which nobody signing in will notice, but which makes guessing slow. `PBKDF2-SHA256`'s help says how that compares with OpenSSL's PBKDF2 on each kind of processor, which is one more reason to use Argon2id for new passwords.

## Two-factor codes

The six-digit codes that authenticator apps show for two-factor sign-in come from `HMAC-SHA1` of the time, counted in steps of 30 seconds, with a secret key that the app got in base32. This works one out:

```forth
CREATE STEP 8 CHARS ALLOT
: TOTP ( addr u time -- n )
    30 / STEP 8 BE!  STEP 8 2SWAP HMAC-SHA1
    DROP DUP 19 CHARS + C@ 15 AND CHARS +  4 BE@  $7FFFFFFF AND  1000000 MOD ;
S" GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ" BASE32> 59 TOTP .  \ 287082
```

`BE!` writes the step as an 8-byte message, and the last byte of the signature says where to take 4 bytes from for the code. `$7FFFFFFF AND` clears the top bit of those 4 bytes, as the standard for these codes says, so the number is never negative, and its last six digits are the code. With `NOW` in place of 59, `TOTP` leaves the code that an app would show now.

## Encryption and signatures

Encrypting and signing need code that cryptographers have checked, so rather than build them in, Ian's Forth leaves them to the `crypto` package, which carries [libsodium](https://libsodium.org) for every platform that Ian's Forth runs on. In a project, `--get` fetches it:

```sh
ians-forth --get crypto https://github.com/IanWold/Forth.Crypto v0.1.0
```

Its keys are bytes, and `>PEM` turns bytes into text to keep in a file, which `PEM>` reads back:

```forth
32 RANDOM-BYTES S" SECRET KEY" >PEM S" station.pem" SPIT-FILE
S" station.pem" SLURP-FILE  2DUP PEM> NIP .  DROP FREE THROW  \ 32
```

`PEM>` throws -39 for text that ends before the PEM does, such as a key file that was cut short:

```forth
S" -----BEGIN SECRET KEY-----" PEM>  \ PEM>: Requires an -----END line for the -----BEGIN line at index 0, but the text ends at index 26.
```

`ENCRYPT` encrypts bytes with a key of 32 bytes, and `DECRYPT` gives them back with the same key, or throws an exception if anyone changed them. This encrypts a file with the key from `station.pem`, and keeps the encrypted bytes in base64, since `SPIT-FILE` writes text:

```forth secure.fth
REQUIRE crypto
VARIABLE STATION-KEY  S" station.pem" SLURP-FILE  2DUP PEM> STATION-KEY $!  DROP FREE THROW
S" readings.csv" SLURP-FILE  2DUP >UTF8 STATION-KEY $@ ENCRYPT >BASE64 S" readings.enc" SPIT-FILE  DROP FREE THROW
S" readings.enc" SLURP-FILE  2DUP BASE64> STATION-KEY $@ DECRYPT UTF8> TYPE  DROP FREE THROW
```

`SIGNATURE` signs a message with a secret key, and `VERIFY` checks it with the public key that goes with it, so you can tell that a message came from whoever has the secret key and hasn't changed. The package's [README](https://github.com/IanWold/Forth.Crypto#readme) shows how, along with sealing a message so that only the holder of a secret key can read it, agreeing on a key with another program, and hashing passwords with Argon2id, and says where its copies of libsodium come from.
