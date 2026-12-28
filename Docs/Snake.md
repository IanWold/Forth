In this tutorial, we'll build a snake game for the terminal. You steer a snake around a box with the arrow keys, it grows each time it eats, and the game ends when it runs into the wall or into itself:

```
┌────────────────────────────────────────────────┐
│                                                │
│                                                │
│                                                │
│                                                │
│                                                │
│                                                │
│                                                │
│          ()                                    │
│                                                │
│              ██████                            │
│                  ██                            │
│                  ██                            │
│                  ██                            │
│                  ██                            │
│                                                │
│                                                │
└────────────────────────────────────────────────┘
Score: 4
```

Along the way, we'll move the cursor around the screen, print in color, read keys as they're pressed, and pick random numbers. It assumes you've read the [tutorial](Tutorial.md).

You can type each piece at the prompt as you go, and try out each word once it's defined. The whole program is at the end, ready to save in a file.

## The board

The board is a grid of squares, 24 across and 16 down:

```forth
24 CONSTANT WIDTH
16 CONSTANT HEIGHT
```

A square's place on the board takes two numbers, its column and its row, counting from 0 at the top left. One number is easier to keep track of, though, so we'll give each square one: its row times the width, plus its column.

`XY>POS` works out that number, and `POS>XY` turns it back into the column and the row with `/MOD`, which leaves the remainder and the quotient of a division:

```forth
: XY>POS ( x y -- pos )  WIDTH * + ;
: POS>XY ( pos -- x y )  WIDTH /MOD ;
5 2 XY>POS .  \ 53
53 POS>XY .S 2DROP  \ <2> 5 2
```

`AT-XY` moves the cursor to a column and a row of the screen, so that whatever is printed next goes there. A character in a terminal is about twice as tall as it is wide, so we'll make each square two characters wide, which makes it square. The wall around the board takes up the first column and the first row, so `AT-SQUARE` moves the cursor one step further in each direction:

```forth
: AT-SQUARE ( pos -- )  POS>XY  SWAP 2* 1+  SWAP 1+  AT-XY ;
```

`PAGE` clears the screen and moves the cursor to the top left, and `.BOARD` draws the wall from there. Its name starts with a dot, like `.` and `.S`, because it prints something:

```forth
: EDGE ( -- )  WIDTH 2* 0 DO ." ─" LOOP ;
: .BOARD ( -- )
    PAGE
    ." ┌" EDGE ." ┐" CR
    HEIGHT 0 DO  ." │" WIDTH 2* SPACES ." │" CR  LOOP
    ." └" EDGE ." ┘" CR ;
```

Type `.BOARD` at the prompt to see it.

## The snake

We'll keep the snake as a list of the squares it covers, from its head to its tail. `CREATE` makes a word that leaves an address, and `ALLOT` reserves memory after it. Each number in memory takes up a cell, and `CELLS` works out how much memory that many cells need, so `BODY` has room for a number for each square on the board, which is enough for the longest snake.

`LENGTH` holds how many squares the snake covers. `SEGMENT` leaves the address of one of them, counting from 0 at the head, and `HEAD` leaves the square that the head is on:

```forth
CREATE BODY  WIDTH HEIGHT * CELLS ALLOT
VARIABLE LENGTH
: SEGMENT ( n -- addr )  CELLS BODY + ;
: HEAD ( -- pos )  0 SEGMENT @ ;
```

A new snake is three squares long, in the middle of the board:

```forth
: NEW-SNAKE ( -- )
    3 LENGTH !
    LENGTH @ 0 DO  WIDTH 2/ I -  HEIGHT 2/  XY>POS  I SEGMENT !  LOOP ;
```

To check where the snake is without drawing it, `.BODY` prints the column and the row of each segment. `0 .R` prints a number without the space that `.` puts after it:

```forth
: .BODY ( -- )  LENGTH @ 0 DO  I SEGMENT @ POS>XY  SWAP 0 .R ." ," .  LOOP ;
NEW-SNAKE .BODY  \ 12,8 11,8 10,8
```

The snake is green. `FG` sets the color of what's printed next, and `DEFAULT-COLOR` goes back to the terminal's own color. `.EMPTY` clears a square by printing spaces over it:

```forth
: .SNAKE ( pos -- )  AT-SQUARE  GREEN FG ." ██"  DEFAULT-COLOR ;
: .EMPTY ( pos -- )  AT-SQUARE  2 SPACES ;
```

## Moving

`DX` and `DY` hold the way the snake is going, as the number of squares it moves across and down each step. `NEXT-HEAD` works out where the head goes next:

```forth
VARIABLE DX
VARIABLE DY
: NEXT-HEAD ( -- x y )  HEAD POS>XY  DY @ +  SWAP DX @ +  SWAP ;
1 DX !  0 DY !
NEXT-HEAD .S 2DROP  \ <2> 13 8
```

To move, every segment takes the place of the one in front of it, and the head goes to its new square. `MOVE` copies the whole list one cell further along in one go, and then `CRAWL` puts the new head at the front:

```forth
: CRAWL ( pos -- )  BODY  1 SEGMENT  LENGTH @ CELLS  MOVE  0 SEGMENT ! ;
NEXT-HEAD XY>POS CRAWL .BODY  \ 13,8 12,8 11,8
```

The old tail is still in the list, just past the end of it, which comes in handy twice. That square has to be cleared on the screen, so `LEFT-BEHIND` leaves it. And when the snake eats, it grows by one, which only takes adding 1 to `LENGTH` to count the old tail in again:

```forth
: LEFT-BEHIND ( -- pos )  LENGTH @ SEGMENT @ ;
LEFT-BEHIND POS>XY .S 2DROP  \ <2> 10 8
```

## Crashing

The snake crashes if its head goes off the board, or onto a square that the snake already covers. `WITHIN` checks whether a number is from one number up to another, not including the last, so `OUTSIDE?` uses it to check the column and the row:

```forth
: OUTSIDE? ( x y -- flag )  0 HEIGHT WITHIN 0=  SWAP 0 WIDTH WITHIN 0=  OR ;
24 8 OUTSIDE? .  \ -1
23 8 OUTSIDE? .  \ 0
```

`BITES?` starts with false and compares the square with each segment in turn, using `OR` to keep any match, so it ends up true if any of them matched:

```forth
: BITES? ( pos -- flag )  FALSE  LENGTH @ 0 DO  OVER I SEGMENT @ = OR  LOOP  NIP ;
12 8 XY>POS BITES? .  \ -1
12 9 XY>POS BITES? .  \ 0
```

`CRASH?` puts the two together. It checks the board first, because a column or row that's off the board gives the number of some other square:

```forth
: CRASH? ( x y -- flag )  2DUP OUTSIDE? IF 2DROP TRUE ELSE XY>POS BITES? THEN ;
```

## Food

`CHOOSE` leaves a random number from 0 up to the number it's given, not including it, so `WIDTH HEIGHT * CHOOSE` picks a square anywhere on the board. `PLACE-FOOD` keeps picking until it finds one that the snake isn't on:

```forth
VARIABLE FOOD
: PLACE-FOOD ( -- )  BEGIN  WIDTH HEIGHT * CHOOSE  DUP BITES?  WHILE  DROP  REPEAT  FOOD ! ;
```

`BEGIN`, `WHILE` and `REPEAT` make a loop that checks its flag in the middle: while `BITES?` is true, it drops the square and goes back to `BEGIN` for another. The random numbers are different every time Ian's Forth starts, but setting `SEED` makes them the same each time, which helps when you're trying something out:

```forth
42 TO SEED  PLACE-FOOD  FOOD @ POS>XY .S 2DROP  \ <2> 20 11
```

The food is red. Each time the snake eats, the score goes up by one, the snake grows, and new food appears. `.SCORE` prints the score under the board:

```forth
VARIABLE SCORE
: .FOOD ( -- )  FOOD @ AT-SQUARE  RED FG ." ()"  DEFAULT-COLOR ;
: .SCORE ( -- )  0 HEIGHT 2 + AT-XY  ." Score: " SCORE @ . ;
: EAT ( -- )  1 LENGTH +!  1 SCORE +!  PLACE-FOOD .FOOD .SCORE ;
```

## One step at a time

`STEP` moves the snake one square. If the snake would crash, it stores false in `PLAYING`, which ends the game, and `EXIT` leaves the word at once. Otherwise, it crawls and draws the new head, and then either eats, or clears the square that the tail left behind:

```forth
VARIABLE PLAYING
: STEP ( -- )
    NEXT-HEAD  2DUP CRASH? IF  2DROP FALSE PLAYING !  EXIT  THEN
    XY>POS  DUP CRAWL  .SNAKE
    HEAD FOOD @ = IF  EAT  ELSE  LEFT-BEHIND .EMPTY  THEN ;
```

Only the head and the tail change from one step to the next, so those are the only squares we draw. Drawing the whole board each time would be slower, and it would flicker.

## Steering

The arrow keys turn the snake, by changing `DX` and `DY`. The snake can't turn right around into itself, though, so `TURN` ignores the way that's opposite to the one it's going:

```forth
: TURN ( dx dy -- )
    2DUP  DY @ NEGATE =  SWAP DX @ NEGATE =  AND
    IF  2DROP  ELSE  DY ! DX !  THEN ;
-1 0 TURN  DX @ . DY @ .  \ 1 0
0 -1 TURN  DX @ . DY @ .  \ 0 -1
```

`KEY` waits for a key to be pressed, which would stop the snake in its tracks. So the game asks `EKEY?` first, which says whether a key has been pressed without waiting for one.

`EKEY` reads the key, arrow keys included. `EKEY>FKEY` tells whether it was a special key, such as an arrow, and leaves its number to compare with `K-UP` and the others. Any other key is a character, and `q` quits:

```forth
: STEER ( -- )
    EKEY? 0= IF EXIT THEN
    EKEY EKEY>FKEY IF
        CASE
            K-UP  OF  0 -1 TURN  ENDOF
            K-DOWN  OF  0  1 TURN  ENDOF
            K-LEFT  OF  -1  0 TURN  ENDOF
            K-RIGHT OF  1  0 TURN  ENDOF
        ENDCASE
    ELSE
        [CHAR] q = IF  FALSE PLAYING !  THEN
    THEN ;
```

`CASE` compares a number with the number before each `OF`, and runs the words up to `ENDOF` for the first one that matches. `STEER` reads one key at most each step, so pressing two keys quickly can't turn the snake around before it's moved.

## Playing

`NEW-GAME` sets everything up and draws it. `PLAY` hides the cursor with `CURSOR-HIDE`, so it doesn't flicker around the board, and then steers, takes a step, and waits 120 milliseconds with `MS`, over and over until the game ends:

```forth
: NEW-GAME ( -- )
    NEW-SNAKE  1 DX !  0 DY !  0 SCORE !  TRUE PLAYING !
    .BOARD  LENGTH @ 0 DO  I SEGMENT @ .SNAKE  LOOP
    PLACE-FOOD .FOOD .SCORE ;

: PLAY ( -- )
    CURSOR-HIDE  NEW-GAME
    BEGIN  STEER  STEP  120 MS  PLAYING @ 0= UNTIL
    0 HEIGHT 2 + AT-XY  ." Game over! You scored " SCORE @ . CR ;
```

That's everything the game needs. Type `PLAY` at the prompt, and the snake is off! When the game ends, the prompt shows the cursor again, and you can type `PLAY` for another go.

## The whole program

Here's the whole game, ready to save as `snake.fth`. It leaves out `.BODY`, which was only for trying things out, and ends with `PLAY`, so running the file starts a game:

```forth snake.fth
24 CONSTANT WIDTH
16 CONSTANT HEIGHT

: XY>POS ( x y -- pos )  WIDTH * + ;
: POS>XY ( pos -- x y )  WIDTH /MOD ;
: AT-SQUARE ( pos -- )  POS>XY  SWAP 2* 1+  SWAP 1+  AT-XY ;

: EDGE ( -- )  WIDTH 2* 0 DO ." ─" LOOP ;
: .BOARD ( -- )
    PAGE
    ." ┌" EDGE ." ┐" CR
    HEIGHT 0 DO  ." │" WIDTH 2* SPACES ." │" CR  LOOP
    ." └" EDGE ." ┘" CR ;

CREATE BODY  WIDTH HEIGHT * CELLS ALLOT
VARIABLE LENGTH
: SEGMENT ( n -- addr )  CELLS BODY + ;
: HEAD ( -- pos )  0 SEGMENT @ ;

: NEW-SNAKE ( -- )
    3 LENGTH !
    LENGTH @ 0 DO  WIDTH 2/ I -  HEIGHT 2/  XY>POS  I SEGMENT !  LOOP ;

: .SNAKE ( pos -- )  AT-SQUARE  GREEN FG ." ██"  DEFAULT-COLOR ;
: .EMPTY ( pos -- )  AT-SQUARE  2 SPACES ;

VARIABLE DX
VARIABLE DY
: NEXT-HEAD ( -- x y )  HEAD POS>XY  DY @ +  SWAP DX @ +  SWAP ;
: CRAWL ( pos -- )  BODY  1 SEGMENT  LENGTH @ CELLS  MOVE  0 SEGMENT ! ;
: LEFT-BEHIND ( -- pos )  LENGTH @ SEGMENT @ ;

: OUTSIDE? ( x y -- flag )  0 HEIGHT WITHIN 0=  SWAP 0 WIDTH WITHIN 0=  OR ;
: BITES? ( pos -- flag )  FALSE  LENGTH @ 0 DO  OVER I SEGMENT @ = OR  LOOP  NIP ;
: CRASH? ( x y -- flag )  2DUP OUTSIDE? IF 2DROP TRUE ELSE XY>POS BITES? THEN ;

VARIABLE FOOD
: PLACE-FOOD ( -- )  BEGIN  WIDTH HEIGHT * CHOOSE  DUP BITES?  WHILE  DROP  REPEAT  FOOD ! ;

VARIABLE SCORE
: .FOOD ( -- )  FOOD @ AT-SQUARE  RED FG ." ()"  DEFAULT-COLOR ;
: .SCORE ( -- )  0 HEIGHT 2 + AT-XY  ." Score: " SCORE @ . ;
: EAT ( -- )  1 LENGTH +!  1 SCORE +!  PLACE-FOOD .FOOD .SCORE ;

VARIABLE PLAYING
: STEP ( -- )
    NEXT-HEAD  2DUP CRASH? IF  2DROP FALSE PLAYING !  EXIT  THEN
    XY>POS  DUP CRAWL  .SNAKE
    HEAD FOOD @ = IF  EAT  ELSE  LEFT-BEHIND .EMPTY  THEN ;

: TURN ( dx dy -- )
    2DUP  DY @ NEGATE =  SWAP DX @ NEGATE =  AND
    IF  2DROP  ELSE  DY ! DX !  THEN ;

: STEER ( -- )
    EKEY? 0= IF EXIT THEN
    EKEY EKEY>FKEY IF
        CASE
            K-UP  OF  0 -1 TURN  ENDOF
            K-DOWN  OF  0  1 TURN  ENDOF
            K-LEFT  OF  -1  0 TURN  ENDOF
            K-RIGHT OF  1  0 TURN  ENDOF
        ENDCASE
    ELSE
        [CHAR] q = IF  FALSE PLAYING !  THEN
    THEN ;

: NEW-GAME ( -- )
    NEW-SNAKE  1 DX !  0 DY !  0 SCORE !  TRUE PLAYING !
    .BOARD  LENGTH @ 0 DO  I SEGMENT @ .SNAKE  LOOP
    PLACE-FOOD .FOOD .SCORE ;

: PLAY ( -- )
    CURSOR-HIDE  NEW-GAME
    BEGIN  STEER  STEP  120 MS  PLAYING @ 0= UNTIL
    0 HEIGHT 2 + AT-XY  ." Game over! You scored " SCORE @ . CR ;

PLAY
```

Then run it:

```sh
ians-forth snake.fth
```

To share the game with someone who doesn't have Ian's Forth, `ians-forth --build snake.fth -o snake` makes it into a command of its own, as the [scripting guide](Scripting.md) explains.

## Making it your own

Here are a few ways to take the game further:

- Make the snake speed up as it grows, by waiting less in `PLAY` as the score goes up. `MAX` keeps the wait from getting too short.
- Let the snake go through a wall and come out on the other side, by changing `NEXT-HEAD` and `CRASH?`.
- Keep the best score in a file between games, with `SLURP-FILE` and `SPIT-FILE` from the [scripting guide](Scripting.md).
- Fit the board to the terminal, with the number of rows and columns that `FORM` leaves.
