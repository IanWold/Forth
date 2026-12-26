\ Command line: ians-forth -e 'REQUIRE net  ALSO NET  S" Accept: text/plain" HTTP-HEADER  S" http://localhost:8765/header/Accept" HTTP-GET . TYPE CR  STDIN SLURP-FID S" http://localhost:8765/echo" HTTP-POST . TYPE CR'
\ Input: Hello from standard input
\ Output: 200 text/plain
\ Output: 200 POST Hello from standard input
