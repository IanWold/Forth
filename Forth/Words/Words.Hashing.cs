using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Forth;

internal static partial class Words {
    private const long MaxRounds = 10_000_000;

    private static WordSet HashWords() => new("Hashes and checksums") {
        ["SHA256", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the SHA-256 hash of the bytes in the string, as a string of 32 bytes.
            >HEX shows it as the 64 hexadecimal digits that sha256sum prints:

                S" abc" SHA256 >HEX TYPE  \ ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad

            The hash of a file is the one that sha256sum prints for it, when the file is opened with BIN:

                S" abc" S" abc.txt" SPIT-FILE
                S" abc.txt" R/O BIN OPEN-FILE THROW  DUP SLURP-FID  2DUP SHA256 >HEX TYPE  DROP FREE THROW  CLOSE-FILE THROW
                \ ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad

            >BASE64 shows it the way web services often want it:

                S" abc" SHA256 >BASE64 TYPE  \ ungWv48Bz+pBQUDeXa4iI7ADYaOWF3qctBD/YfIAFa0=

            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text:

                S" café" >UTF8 SHA256 >HEX TYPE  \ 850f7dc43910ff890f8879c0ed26fe697c93a067ad93a7d50f466a7028a9bf4e

            SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, SHA1, SHA512, OPEN-HASH, >HEX, >BASE64, SLURP-FID
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushBytes(state, new Sha256().Hash(bytes))),

        ["HMAC-SHA256", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the HMAC-SHA256 of the message addr1 u1 with the key addr2 u2, as a string of 32 bytes.
            Web services use it to sign requests with a secret key that both sides know.
            >HEX shows it as hexadecimal digits:

                S" GET /orders" S" secret" HMAC-SHA256 >HEX TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890

            Some services want the signature in base64:

                S" GET /orders" S" secret" HMAC-SHA256 >BASE64 TYPE  \ ZDfti7mJlwmz0BiG72Dk96y/iov1gXsSo7HfQcc3qJA=

            Some sign in steps, with each signature as the key for the next, so the bytes can go straight back in as the key:

                S" 20261214" S" secret" HMAC-SHA256  S" us-east-1" 2SWAP HMAC-SHA256 >HEX TYPE
                \ 6bd0d883e5f6f8f3f42f0347104132fe08fffe164cca645694f3cbeccc19eca8

            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.
            It works on a copy of the key outside Forth's memory, and doesn't clear the copy afterwards, so the key can stay in the process's memory until that memory is reused.

            HMAC-SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, HMAC-SHA1, HMAC-SHA512, OPEN-HMAC, DIGEST?, >HEX, >BASE64
            """,
            Lifetime.ShortLived()
        ] =
            Signing(() => new Sha256()),

        ["SHA1", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the SHA-1 hash of the bytes in the string, as a string of 20 bytes.
            >HEX shows it as the 40 hexadecimal digits that sha1sum prints:

                S" abc" SHA1 >HEX TYPE  \ a9993e364706816aba3e25717850c26c9cd0d89d

            SHA1 is for compatibility with the formats and protocols that already use SHA-1, not for new security, since people can make two strings with the same SHA-1 hash.
            Use SHA256 for anything new that someone might try to forge.
            Git names each file that it stores by the SHA-1 of the file after a short header:

                S\" blob 6\zhello\n" SHA1 >HEX TYPE  \ ce013625030ba8dba906f756967f9e9ca394464a

            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            SHA1 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, HMAC-SHA1, MD5, >HEX
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushBytes(state, new Sha1().Hash(bytes))),

        ["HMAC-SHA1", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the HMAC-SHA1 of the message addr1 u1 with the key addr2 u2, as a string of 20 bytes.

                S" what do ya want for nothing?" S" Jefe" HMAC-SHA1 >HEX TYPE  \ effcdf6ae5eb2fa2d27416d5f184df9c259a7c79

            SHA-1's weakness doesn't make HMAC-SHA1 unsafe, and older web services still sign requests with it.
            The six-digit codes that authenticator apps show for two-factor sign-in come from it, with the time as the message and a secret key that BASE32> reads.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.
            It works on a copy of the key outside Forth's memory, and doesn't clear the copy afterwards, so the key can stay in the process's memory until that memory is reused.

            HMAC-SHA1 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, SHA1, BASE32>, BE!
            """,
            Lifetime.ShortLived()
        ] =
            Signing(() => new Sha1()),

        ["SHA512", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the SHA-512 hash of the bytes in the string, as a string of 64 bytes.
            >HEX shows it as the 128 hexadecimal digits that sha512sum prints:

                S" abc" SHA512 >HEX TYPE  \ ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f

            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            SHA512 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, HMAC-SHA512, >HEX
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushBytes(state, new Sha512().Hash(bytes))),

        ["HMAC-SHA512", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the HMAC-SHA512 of the message addr1 u1 with the key addr2 u2, as a string of 64 bytes.

                S" what do ya want for nothing?" S" Jefe" HMAC-SHA512 >HEX TYPE
                \ 164b7a7bfcf819e2e395fbe73b56e0a387bd64222e831fd610270cd7ea2505549758bf75c05a994a6d034f65f8f0e6fdcaeab1a34d4a6b4b636e070a38bce737

            Some web services, such as cryptocurrency exchanges, sign requests with it.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.
            It works on a copy of the key outside Forth's memory, and doesn't clear the copy afterwards, so the key can stay in the process's memory until that memory is reused.

            HMAC-SHA512 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, SHA512, DIGEST?
            """,
            Lifetime.ShortLived()
        ] =
            Signing(() => new Sha512()),

        ["MD5", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the MD5 hash of the bytes in the string, as a string of 16 bytes.
            >HEX shows it as the 32 hexadecimal digits that md5sum prints:

                S" abc" MD5 >HEX TYPE  \ 900150983cd24fb0d6963f7d28e17f72

            MD5 is for compatibility with the older file formats and protocols that already use it, not for new security, since people can make two strings with the same MD5 hash in seconds.
            Use SHA256 for anything new that someone might try to forge, and CRC32 where only accidental damage matters.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            MD5 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, SHA1, CRC32, >HEX
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushBytes(state, new Md5().Hash(bytes))),

        ["PBKDF2-SHA256", """
            ( addr1 u1 addr2 u2 u -- addr3 u3 )

            Leaves a key of 32 bytes made from the password addr1 u1 and the salt addr2 u2, with u rounds of HMAC-SHA256.
            The example uses 1000 rounds to stay quick, and a real key needs far more:

                S" correct horse" S" salt" 1000 PBKDF2-SHA256 >HEX TYPE  \ 6e8453a042a842bdb62de0d3c870ec1241e90ec0ce4f2589ab5e87927122c1e5

            PBKDF2-SHA256 is for compatibility with the formats and systems that already keep keys made with PBKDF2, and the key is the same as the one Python's hashlib.pbkdf2_hmac makes with SHA-256.
            For new passwords, use PASSWORD-HASH from the crypto package, which uses Argon2id, as OWASP recommends first.
            The rounds make it slow on purpose, so that someone who gets the keys can't try many passwords to find one that makes them.
            OWASP recommends 600000 rounds, which take about a quarter of a second on a recent x64 laptop.
            That's about four times as long as OpenSSL's PBKDF2 takes there, since .NET doesn't give Ian's Forth the processor's SHA instructions on x64, so in the same time a program affords a quarter of the rounds, which makes guessing four times cheaper.
            On an Arm64 processor with SHA-256 instructions, as every Apple silicon Mac has, it uses them, so it's faster there.
            Store the key rather than the password, and check a password by making its key again and comparing them with DIGEST?.
            Each password needs a salt of its own, such as 16 bytes from RANDOM-BYTES, kept with the key, so that two people with the same password don't get the same key.
            It works on copies of the password and the salt outside Forth's memory, and doesn't clear the copies afterwards, so the password can stay in the process's memory until that memory is reused.
            It takes at most 10,000,000 rounds, about four seconds, so a count of rounds that comes from outside the program can't keep it busy for hours.
            It throws exception -24 if u is less than 1 or more than 10,000,000, and -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            PBKDF2-SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, DIGEST?, RANDOM-BYTES
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                if (state.Stack.Count < 5) {
                    return Errors.Underflow(5);
                }

                var rounds = state.Stack.Pop();
                var saltValid = TryPopRegion(state, out var salt, out var saltLength);
                var passwordValid = TryPopRegion(state, out var password, out var passwordLength);

                if (!saltValid || !passwordValid) {
                    return Errors.Range();
                }

                if (rounds is < 1 or > MaxRounds) {
                    return Errors.Argument($"Requires from 1 to {MaxRounds} rounds, not {rounds}.");
                }

                if (ReadBytes(state, password, passwordLength, out var key) is Error badPassword) {
                    return badPassword;
                }

                if (ReadBytes(state, salt, saltLength, out var start) is Error badSalt) {
                    return badSalt;
                }

                var hmac = new Hmac(() => new Sha256(), key);
                var block = new byte[start.Length + 4];
                var link = new byte[hmac.Size];
                var result = new byte[hmac.Size];

                start.CopyTo(block, 0);

                block[^1] = 1;
                
                hmac.Sign(block, link);
                link.CopyTo(result, 0);

                for (var round = 1L; round < rounds; round++) {
                    hmac.Sign(link, link);

                    for (var i = 0; i < result.Length; i++) {
                        result[i] ^= link[i];
                    }

                    if ((round & 1023) == 0 && state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                        return interrupted;
                    }
                }

                return PushBytes(state, result);
            }),

        ["OPEN-HASH", """
            ( xt -- fileid )

            Leaves a file id, fileid, that hashes what's written to it with the word whose execution token is xt, which is ' SHA256, ' SHA1, ' SHA512, ' MD5, ' CRC32 or ' ADLER32.
            DIGEST leaves the hash so far, which is what xt gives for the same bytes, however they were split:

                ' SHA256 OPEN-HASH VALUE HASHER
                S" ab" HASHER WRITE-FILE THROW  S" c" HASHER WRITE-FILE THROW
                HASHER DIGEST >HEX TYPE  \ ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad
                HASHER CLOSE-FILE THROW

            So a download or a log is hashed as it's copied, through COPY-FID or OPEN-TEE, without holding all of it in memory:

                S" abc" S>FILE VALUE DOWNLOAD
                ' SHA256 OPEN-HASH VALUE HASHER
                DOWNLOAD HASHER COPY-FID THROW
                HASHER DIGEST >HEX TYPE  \ ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad
                HASHER CLOSE-FILE THROW  DOWNLOAD CLOSE-FILE THROW

            With ' CRC32 or ' ADLER32, CHECKSUM leaves the checksum so far as the number that the word leaves, and DIGEST leaves it as 4 bytes.
            OPEN-HMAC signs what's written to it with a key, in the same way.
            It's a value of WRITER and CLOSER, and each character written is a byte, so one above 255 throws exception -12 before any of the string is hashed, and OPEN-TEXT over it hashes text as UTF-8.
            It throws exception -24 if xt isn't one of those six words.

            OPEN-HASH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DIGEST, CHECKSUM, OPEN-HASH-EXECUTE, OPEN-HMAC, SHA256, OPEN-TEE, COPY-FID
            """,
            Lifetime.Caller("The new file id", "CLOSE-FILE")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                Func<Hasher>? make = word.Name switch {
                    "SHA256" => () => new Sha256(),
                    "SHA1" => () => new Sha1(),
                    "SHA512" => () => new Sha512(),
                    "MD5" => () => new Md5(),
                    "CRC32" => () => new ChecksumHasher(Checksum.Crc32, 0),
                    "ADLER32" => () => new ChecksumHasher(Checksum.Adler32, 1),
                    _ => null,
                };

                if (make is null || !ReferenceEquals(word, BuiltIn(word.Name))) {
                    return Errors.Argument($"Requires the execution token of SHA256, SHA1, SHA512, MD5, CRC32 or ADLER32, not of {word.Name}.");
                }

                stateStack.Push(state.OpenFile(new HashFid(word.Name, make)));

                return Result.Ok;
            }),

        ["OPEN-HASH-EXECUTE", """
            ( i*x xt1 xt2 -- j*x )

            Makes a file id that hashes with xt1, as OPEN-HASH does, runs the word with the execution token xt2 with the file id on top of the stack, and closes the file id when xt2 ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ), and uses DIGEST before it ends:

                : HASH-OF ( addr u -- )  ['] SHA1 [: >R  R@ WRITE-FILE THROW  R> DIGEST >HEX TYPE ;] OPEN-HASH-EXECUTE ;
                S" abc" HASH-OF  \ a9993e364706816aba3e25717850c26c9cd0d89d

            It throws exception -24 if xt1 isn't the execution token of SHA256, SHA1, SHA512, MD5, CRC32 or ADLER32.

            OPEN-HASH-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-HASH, DIGEST, SCOPE-EXECUTE
            """,
            Lifetime.Lent("file id", "closed")
        ] =
            Scoped("OPEN-HASH", Releasing("OPEN-HASH-EXECUTE", "CLOSE-FILE"), ior: false),

        ["DIGEST", """
            ( fileid -- addr u )

            Leaves the hash of what has been written so far to the file id fileid from OPEN-HASH, as a string of bytes, 32 for SHA256, 20 for SHA1, 64 for SHA512, 16 for MD5, and 4 for CRC32 and ADLER32, most significant first.
            The file id goes on hashing what's written after it, so a program can check a hash at each step:

                ' MD5 OPEN-HASH VALUE HASHER
                HASHER DIGEST >HEX TYPE  \ d41d8cd98f00b204e9800998ecf8427e
                S" abc" HASHER WRITE-FILE THROW
                HASHER DIGEST >HEX TYPE  \ 900150983cd24fb0d6963f7d28e17f72
                HASHER CLOSE-FILE THROW

            For a file id from OPEN-HMAC, it leaves the signature, as many bytes as the HMAC word leaves.
            It throws exception -37 if fileid isn't open, and -269 if it didn't come from OPEN-HASH or OPEN-HMAC.
            DIGEST? compares two hashes in a time that doesn't depend on where they differ.

            DIGEST isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-HASH, OPEN-HMAC, CHECKSUM, DIGEST?, >HEX, SHA256
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var id = stateStack.Pop();

                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                if (file is not HashFid hash) {
                    return new Error(Errors.InvalidHandle, "Requires a file id from OPEN-HASH or OPEN-HMAC.");
                }

                return PushBytes(state, hash.Sum());
            }),

        ["CHECKSUM", """
            ( fileid -- x )

            Leaves the checksum of what has been written so far to the file id fileid from OPEN-HASH with ' CRC32 or ' ADLER32, as the number that CRC32 or ADLER32 leaves for the same bytes, however they were split:

                ' CRC32 OPEN-HASH VALUE CHECKED
                S" 1234" CHECKED WRITE-FILE THROW  S" 56789" CHECKED WRITE-FILE THROW
                CHECKED CHECKSUM HEX.  \ $CBF43926
                CHECKED CLOSE-FILE THROW

            So a program checks a download against the CRC-32 that came with it as the download is copied, through COPY-FID or OPEN-TEE, without holding all of it in memory.
            DIGEST leaves the same checksum as 4 bytes, most significant first, as Go's Sum does, so >HEX shows the digits that HEX. does, in lowercase.
            The file id goes on adding what's written after it, as it does for DIGEST.
            It throws exception -24 if fileid came from OPEN-HASH with a cryptographic hash, such as ' SHA256, or from OPEN-HMAC, -269 if it came from neither, and -37 if it isn't open.

            CHECKSUM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-HASH, DIGEST, CRC32, ADLER32
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var id = stateStack.Pop();

                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                if (file is not HashFid hash) {
                    return new Error(Errors.InvalidHandle, "Requires a file id from OPEN-HASH.");
                }

                if (hash.Hasher is not ChecksumHasher checksum) {
                    return Errors.Argument($"Requires a file id from OPEN-HASH with a checksum, such as ' CRC32, not ' {hash.Name}.");
                }

                stateStack.Push(checksum.Value);

                return Result.Ok;
            }),

        ["OPEN-HMAC", """
            ( addr u xt -- fileid )

            Leaves a file id, fileid, that signs what's written to it with the key addr u, using the word whose execution token is xt, which is ' HMAC-SHA256, ' HMAC-SHA1 or ' HMAC-SHA512.
            DIGEST leaves the signature so far, which is what xt gives for the same message and key, however the message was split:

                S" secret" ' HMAC-SHA256 OPEN-HMAC VALUE SIGNER
                S" GET " SIGNER WRITE-FILE THROW  S" /orders" SIGNER WRITE-FILE THROW
                SIGNER DIGEST >HEX TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890
                SIGNER CLOSE-FILE THROW

            So an upload or the body of a request is signed as it's copied, through COPY-FID or OPEN-TEE, without holding all of it in memory, and DIGEST? checks it against the signature that came with it.
            It's a value of WRITER and CLOSER, and each character written is a byte, so one above 255 throws exception -12 before any of the string is signed, and OPEN-TEXT over it signs text as UTF-8.
            It copies the key outside Forth's memory as it makes the file id, and doesn't clear the copy afterwards, so the key can stay in the process's memory until that memory is reused.
            It throws exception -24 if xt isn't one of those three words, and -12 if a character of the key is above 255.

            OPEN-HMAC isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-HMAC-EXECUTE, HMAC-SHA256, DIGEST, DIGEST?, OPEN-HASH
            """,
            Lifetime.Caller("The new file id", "CLOSE-FILE")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (!TryPopRegion(state, out var key, out var keyLength)) {
                    return Errors.Range();
                }

                Func<Digest>? make = word.Name switch {
                    "HMAC-SHA256" => () => new Sha256(),
                    "HMAC-SHA1" => () => new Sha1(),
                    "HMAC-SHA512" => () => new Sha512(),
                    _ => null,
                };

                if (make is null || !ReferenceEquals(word, BuiltIn(word.Name))) {
                    return Errors.Argument($"Requires the execution token of HMAC-SHA256, HMAC-SHA1 or HMAC-SHA512, not of {word.Name}.");
                }

                if (ReadBytes(state, key, keyLength, out var secret) is Error badKey) {
                    return badKey;
                }

                stateStack.Push(state.OpenFile(new HashFid(word.Name, () => new Hmac(make, secret))));

                return Result.Ok;
            }),

        ["OPEN-HMAC-EXECUTE", """
            ( i*x addr u xt1 xt2 -- j*x )

            Makes a file id that signs with the key addr u and the word whose execution token is xt1, as OPEN-HMAC does, runs the word with the execution token xt2 with the file id on top of the stack, and closes the file id when xt2 ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ), and uses DIGEST before it ends:

                : SIGNED ( fileid -- )  >R  S" GET /orders" R@ WRITE-FILE THROW  R> DIGEST >BASE64 TYPE ;
                S" secret" ' HMAC-SHA256 ' SIGNED OPEN-HMAC-EXECUTE  \ ZDfti7mJlwmz0BiG72Dk96y/iov1gXsSo7HfQcc3qJA=

            It throws exception -24 if xt1 isn't the execution token of HMAC-SHA256, HMAC-SHA1 or HMAC-SHA512.

            OPEN-HMAC-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-HMAC, DIGEST, SCOPE-EXECUTE
            """,
            Lifetime.Lent("file id", "closed")
        ] =
            Scoped("OPEN-HMAC", Releasing("OPEN-HMAC-EXECUTE", "CLOSE-FILE"), ior: false),

        ["DIGEST?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves true if the two strings are the same, comparing them in constant time, so it takes as long however much of them matches.

                S" GET /orders" S" secret" HMAC-SHA256 SAVE-MEM  OVER FREE-LATER DROP
                S" GET /orders" S" secret" HMAC-SHA256  DIGEST? .  \ -1

            Use it to check a signature, a key or a token that someone sent.
            COMPARE stops at the first difference, so the time it took would tell someone who's guessing how much of a guess was right.
            Strings of different lengths are different at once, since the length of a digest is no secret.

            DIGEST? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, PBKDF2-SHA256, COMPARE
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                state.Stack.Push(Flag(firstLength == secondLength && CryptographicOperations.FixedTimeEquals(MemoryMarshal.AsBytes(state.Memory.Span(first, firstLength)), MemoryMarshal.AsBytes(state.Memory.Span(second, secondLength)))));

                return Result.Ok;
            }),

        ["CRC32", """
            ( addr u -- x )

            Leaves the CRC-32 of the bytes in the string, a checksum that finds damaged data.
            Zip, gzip and PNG files keep one for each part:

                S" 123456789" CRC32 HEX.  \ $CBF43926

            A checksum isn't a cryptographic hash.
            It finds accidental damage, such as a cut-off download or a flipped bit, but anyone can change the bytes and make the CRC-32 match, so use SHA256 or HMAC-SHA256 where someone might change them on purpose.
            It's the same as Python's zlib.crc32.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            CRC32 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ADLER32, OPEN-HASH, CHECKSUM, CRC16-MODBUS, CRC16-XMODEM, SHA256
            """
        ] =
            Bytes((state, bytes) => {
                state.Stack.Push(Checksum.Crc32(bytes));

                return Result.Ok;
            }),

        ["CRC16-MODBUS", """
            ( addr u -- x )

            Leaves the CRC-16 that Modbus puts at the end of each message on a serial line, a checksum that finds damaged data.

                S" 123456789" CRC16-MODBUS HEX.  \ $4B37

            Modbus sends it low byte first, so LE! adds it to a message:

                CREATE REQUEST 8 CHARS ALLOT
                S" 010300000001" HEX> REQUEST SWAP MOVE
                REQUEST 6 CRC16-MODBUS  REQUEST 6 CHARS + 2 LE!
                REQUEST 8 >HEX TYPE  \ 010300000001840a

            There are many kinds of CRC-16, and CRC16-XMODEM is another.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            CRC16-MODBUS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CRC16-XMODEM, CRC32, LE!, OPEN-SERIAL
            """
        ] =
            Bytes((state, bytes) => {
                var crc = 0xFFFF;

                foreach (var value in bytes) {
                    crc ^= value;

                    for (var bit = 0; bit < 8; bit++) {
                        crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1;
                    }
                }

                state.Stack.Push(crc);

                return Result.Ok;
            }),

        ["CRC16-XMODEM", """
            ( addr u -- x )

            Leaves the CRC-16 that XMODEM, YMODEM and ZMODEM send after each block of a file, a checksum that finds damaged data.

                S" 123456789" CRC16-XMODEM HEX.  \ $31C3

            It's the CRC-16 with the CCITT polynomial that starts from 0, and those protocols send it high byte first, as BE! writes it.
            There are many kinds of CRC-16, and CRC16-MODBUS is another.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            CRC16-XMODEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CRC16-MODBUS, CRC32, BE!
            """
        ] =
            Bytes((state, bytes) => {
                var crc = 0;

                foreach (var value in bytes) {
                    crc ^= value << 8;

                    for (var bit = 0; bit < 8; bit++) {
                        crc = ((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1) & 0xFFFF;
                    }
                }

                state.Stack.Push(crc);

                return Result.Ok;
            }),

        ["ADLER32", """
            ( addr u -- x )

            Leaves the Adler-32 checksum of the bytes in the string, which zlib puts at the end of the data that it compresses.

                S" Wikipedia" ADLER32 HEX.  \ $11E60398

            It's quicker to work out than CRC32, but finds less damage in short strings.
            Like CRC32, it's a checksum rather than a cryptographic hash, so it finds accidental damage but not changes made on purpose.
            It's the same as Python's zlib.adler32.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            ADLER32 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CRC32, OPEN-HASH, CHECKSUM
            """
        ] =
            Bytes((state, bytes) => {
                state.Stack.Push(Checksum.Adler32(bytes));

                return Result.Ok;
            }),

        ["FNV1A", """
            ( addr u -- x )

            Leaves the 64-bit FNV-1a hash of the bytes in the string, a quick hash that spreads strings evenly over its values.

                S" hello" FNV1A HEX.  \ $A430D84680AABD0B

            That suits choosing where to keep something, such as which of 8 servers, or a slot in a cache or a Bloom filter:

                S" user-42" FNV1A 0 8 UM/MOD DROP .  \ 3

            People can easily make strings with the same hash, so it isn't for security.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            FNV1A isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, CRC32, UM/MOD
            """
        ] =
            Bytes((state, bytes) => {
                var hash = 0xcbf29ce484222325UL;

                foreach (var value in bytes) {
                    hash = (hash ^ value) * 0x100000001b3UL;
                }

                state.Stack.Push((long)hash);

                return Result.Ok;
            }),
    };

    private static Word Signing(Func<Digest> make) => new(state => {
        if (state.Stack.Count < 4) {
            return Errors.Underflow(4);
        }

        var keyValid = TryPopRegion(state, out var key, out var keyLength);
        var messageValid = TryPopRegion(state, out var message, out var messageLength);

        if (!keyValid || !messageValid) {
            return Errors.Range();
        }

        if (ReadBytes(state, key, keyLength, out var secret) is Error badKey) {
            return badKey;
        }

        if (ReadBytes(state, message, messageLength, out var data) is Error badMessage) {
            return badMessage;
        }

        var hmac = new Hmac(make, secret);
        var mac = new byte[hmac.Size];

        hmac.Sign(data, mac);

        return PushBytes(state, mac);
    });
}
