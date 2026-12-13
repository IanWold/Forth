\ Command line: ians-forth -e ':NONAME ( addr1 u1 addr2 u2 2 -- )  DROP 2SWAP TYPE ." : " TYPE CR ;  STDIN EACH-ROW'
\ Input: name,born
\ Input: "Lovelace, Ada",1815
\ Input: "Hopper,
\ Input: Grace",1906
\ Output: name: born
\ Output: Lovelace, Ada: 1815
\ Output: Hopper,
\ Output: Grace: 1906
