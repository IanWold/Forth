\ Command line: ians-forth --test --cover cover-packages.fth
\ Output: 1 test passed.
\ Output: The one definition ran.
INCLUDE covered/square.fth
T{ 100 SQUARE -> }T
