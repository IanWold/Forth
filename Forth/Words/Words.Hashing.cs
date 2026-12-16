using System.Runtime.CompilerServices;

namespace Forth;

public static partial class Words {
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

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text:

                S" café" >UTF8 SHA256 >HEX TYPE  \ 850f7dc43910ff890f8879c0ed26fe697c93a067ad93a7d50f466a7028a9bf4e

            SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, SHA1, SHA512, >HEX, >BASE64, SLURP-FID
            """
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

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            HMAC-SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, HMAC-SHA1, HMAC-SHA512, DIGEST=, >HEX, >BASE64
            """
        ] =
            Signing(() => new Sha256()),

        ["SHA1", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the SHA-1 hash of the bytes in the string, as a string of 20 bytes.
            >HEX shows it as the 40 hexadecimal digits that sha1sum prints:

                S" abc" SHA1 >HEX TYPE  \ a9993e364706816aba3e25717850c26c9cd0d89d

            SHA-1 is broken for security, because people can make two strings with the same hash, so use SHA256 for that.
            It's still fine for finding damaged data, and for the protocols that ask for it.
            Git names each file that it stores by the SHA-1 of the file after a short header:

                S\" blob 6\zhello\n" SHA1 >HEX TYPE  \ ce013625030ba8dba906f756967f9e9ca394464a

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            SHA1 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, HMAC-SHA1, MD5, >HEX
            """
        ] =
            Bytes((state, bytes) => PushBytes(state, new Sha1().Hash(bytes))),

        ["HMAC-SHA1", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the HMAC-SHA1 of the message addr1 u1 with the key addr2 u2, as a string of 20 bytes.

                S" what do ya want for nothing?" S" Jefe" HMAC-SHA1 >HEX TYPE  \ effcdf6ae5eb2fa2d27416d5f184df9c259a7c79

            SHA-1's weakness doesn't make HMAC-SHA1 unsafe, and older web services still sign requests with it.
            The six-digit codes that authenticator apps show for two-factor sign-in come from it, with the time as the message and a secret key that BASE32> reads.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            HMAC-SHA1 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, SHA1, BASE32>, BE!
            """
        ] =
            Signing(() => new Sha1()),

        ["SHA512", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the SHA-512 hash of the bytes in the string, as a string of 64 bytes.
            >HEX shows it as the 128 hexadecimal digits that sha512sum prints:

                S" abc" SHA512 >HEX TYPE  \ ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            SHA512 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, HMAC-SHA512, >HEX
            """
        ] =
            Bytes((state, bytes) => PushBytes(state, new Sha512().Hash(bytes))),

        ["HMAC-SHA512", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the HMAC-SHA512 of the message addr1 u1 with the key addr2 u2, as a string of 64 bytes.

                S" what do ya want for nothing?" S" Jefe" HMAC-SHA512 >HEX TYPE
                \ 164b7a7bfcf819e2e395fbe73b56e0a387bd64222e831fd610270cd7ea2505549758bf75c05a994a6d034f65f8f0e6fdcaeab1a34d4a6b4b636e070a38bce737

            Some web services, such as cryptocurrency exchanges, sign requests with it.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            HMAC-SHA512 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, SHA512, DIGEST=
            """
        ] =
            Signing(() => new Sha512()),

        ["MD5", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the MD5 hash of the bytes in the string, as a string of 16 bytes.
            >HEX shows it as the 32 hexadecimal digits that md5sum prints:

                S" abc" MD5 >HEX TYPE  \ 900150983cd24fb0d6963f7d28e17f72

            MD5 is broken for security, because people can make two strings with the same hash, so use SHA256 for that.
            It's still fine for finding damaged data, and for the older file formats and protocols that ask for it.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            MD5 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, SHA1, CRC32, >HEX
            """
        ] =
            Bytes((state, bytes) => PushBytes(state, new Md5().Hash(bytes))),

        ["PBKDF2-SHA256", """
            ( addr1 u1 addr2 u2 u -- addr3 u3 )

            Leaves a key of 32 bytes made from the password addr1 u1 and the salt addr2 u2, with u rounds of HMAC-SHA256.

                S" correct horse" S" salt" 1000 PBKDF2-SHA256 >HEX TYPE  \ 6e8453a042a842bdb62de0d3c870ec1241e90ec0ce4f2589ab5e87927122c1e5

            The rounds make it slow on purpose, so that someone who gets the keys can't try many passwords to find one that makes them.
            Store the key rather than the password, and check a password by making its key again and comparing them with DIGEST=.
            Each password needs a salt of its own, such as 16 bytes from RANDOM-BYTES, kept with the key, so that two people with the same password don't get the same key.
            OWASP recommends 600000 rounds.
            The key is the same as the one Python's hashlib.pbkdf2_hmac makes with SHA-256.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -24 if u is less than 1, and -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            PBKDF2-SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, DIGEST=, RANDOM-BYTES
            """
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

                if (rounds < 1) {
                    return Errors.Argument($"Requires at least 1 round, not {rounds}.");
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

        ["DIGEST=", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves true if the two strings are the same, and takes as long however much of them matches.

                S" GET /orders" S" secret" HMAC-SHA256  S" GET /orders" S" secret" HMAC-SHA256  DIGEST= .  \ -1

            Use it to check a signature, a key or a token that someone sent.
            COMPARE stops at the first difference, so the time it took would tell someone who's guessing how much of a guess was right.
            Strings of different lengths are different at once, since the length of a digest is no secret.

            DIGEST= isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, PBKDF2-SHA256, COMPARE
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                state.Stack.Push(Flag(firstLength == secondLength && Same(state.Memory.Span(first, firstLength), state.Memory.Span(second, secondLength))));

                return Result.Ok;

                [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
                static bool Same(ReadOnlySpan<long> a, ReadOnlySpan<long> b) {
                    var difference = 0L;

                    for (var i = 0; i < a.Length; i++) {
                        difference |= a[i] ^ b[i];
                    }

                    return difference == 0;
                }
            }),

        ["CRC32", """
            ( addr u -- x )

            Leaves the CRC-32 of the bytes in the string, a checksum that finds damaged data.
            Zip, gzip and PNG files keep one for each part:

                S" 123456789" CRC32 HEX.  \ $CBF43926

            It's the same as Python's zlib.crc32.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            CRC32 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ADLER32, CRC16-MODBUS, CRC16-XMODEM, SHA256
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
            It's the same as Python's zlib.adler32.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            ADLER32 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CRC32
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
