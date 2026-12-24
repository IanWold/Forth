#!/usr/bin/env ians-forth
\ Input: café
\ Input: second
\ Output: café
\ Output: 7365636f6e640a
\ Output: 480c2336b410f1ad5f8bf1b28944490255804b65350c527787e74ebdd511e3a4
\ Output: text bytes
\ Output: after
PAD 80 STDIN READ-LINE THROW DROP PAD SWAP TYPE CR
STDIN >BYTES SLURP-FID 2DUP >HEX TYPE CR
SHA256 >HEX TYPE CR
." text " S" 62797465730a" HEX> STDOUT >BYTES WRITE-FILE THROW ." after" CR
