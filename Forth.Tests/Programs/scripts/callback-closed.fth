\ The sqlite and net packages free their callbacks when they close what holds them, so more programs than the pool holds can use them in one process
\ Command line: ians-forth --test callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth callback-closed.fth
REQUIRE sqlite
REQUIRE net
ALSO SQL
ALSO NET
T{ S" http://localhost:8765/hello" HTTP-GET NIP SWAP FREE -> 200 0 }T
T{ S" :memory:" OPEN-SQLITE CLOSE-DB -> }T
\ Output: 34 tests passed.
