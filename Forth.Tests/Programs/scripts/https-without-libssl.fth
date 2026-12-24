\ Environment: IANS_FORTH_TEST_NO_LIBSSL=1
\ Error: https-without-libssl.fth:20:34: error: HTTP-GET: Unable to reach https://localhost:8765/hello: Requires OpenSSL's libssl for HTTPS, which isn't installed. [-304]
\ Exit code: 1
INCLUDE ../tester.fth
ALSO NET

TESTING HTTPS WITHOUT LIBSSL THROWS

T{ S" https://localhost:8765/hello" ' HTTP-GET CATCH NIP NIP -> -304 }T
T{ -304 ERROR$ S" Unable to reach https://localhost:8765/hello: Requires OpenSSL's libssl for HTTPS, which isn't installed." COMPARE -> 0 }T
T{ S" http://localhost:8765/redirect/https" ' HTTP-GET CATCH NIP NIP -> -304 }T
T{ S" " S" https://localhost:8765/echo" ' HTTP-POST CATCH NIP NIP NIP NIP -> -304 }T
T{ S" https://localhost:8765/hello" S" hello.txt" ' HTTP-SAVE CATCH NIP NIP NIP NIP -> -304 }T

TESTING PLAIN HTTP STILL WORKS WITHOUT LIBSSL

T{ S" http://localhost:8765/hello" HTTP-GET >R  2DUP S" Hello, world!" COMPARE >R  DROP FREE THROW  R> R> -> 0 200 }T
T{ S" http://localhost:8765/redirect" HTTP-GET >R  2DUP S" Hello, world!" COMPARE >R  DROP FREE THROW  R> R> -> 0 200 }T

S" https://localhost:8765/hello" HTTP-GET
