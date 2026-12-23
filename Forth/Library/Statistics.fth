: FMEAN ( addr u -- ) ( F: -- r )
  DUP >R FSUM R>
  DUP 0= IF  -24 S" Requires at least 1 number." THROW$  THEN
  S>F F/ ;
\G Leaves the mean of the u floating-point numbers in the cells starting at addr, which is their sum divided by u.
\G
\G     VECTOR VALUE TIMES
\G     2.5E TIMES FPUSH  3.5E TIMES FPUSH  4.5E TIMES FPUSH
\G     TIMES CELL+ TIMES @ FMEAN F.  \ 3.5
\G
\G It adds them up as FSUM does, so it's the same as Python's statistics.fmean.
\G It throws exception -24 if u is 0, since nothing has no mean.
\G
\G FMEAN isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: FMEDIAN, FSTDDEV, FSUM, FPUSH

: FINITE? ( F: r -- ) ( -- flag )  FDUP F- F0= ;

CREATE DIGITS 17 CHARS ALLOT
CREATE SHOWN 32 CHARS ALLOT
VARIABLE SHOWING

: SHOW ( addr u -- )  TUCK SHOWN SHOWING @ CHARS + SWAP MOVE  SHOWING +! ;
: ZEROS ( n -- )  0 ?DO  S" 0" SHOW  LOOP ;

: READS-BACK? ( n u -- flag ) ( F: r -- r )
  DIGITS SWAP ROT OVER -  S" %sE%d" FORMAT >FLOAT 0= IF  FALSE EXIT  THEN  FOVER F= ;

: SHORTEST ( F: r -- ) ( -- n u )
  17 1 DO
    FDUP DIGITS I REPRESENT 2DROP  DUP I READS-BACK? IF  FDROP I UNLOOP EXIT  THEN  DROP
  LOOP
  DIGITS 17 REPRESENT 2DROP 17 ;

: SCIENTIFIC ( n u -- )
  DIGITS 1 SHOW
  DUP 1 > IF  S" ." SHOW  DIGITS CHAR+ OVER 1- SHOW  THEN  DROP
  1- DUP 0< IF  [CHAR] -  ELSE  [CHAR] +  THEN  SWAP ABS  S" E%c%02d" FORMAT SHOW ;

: FIXED ( n u -- )
  OVER 1 < IF  S" 0." SHOW  SWAP NEGATE ZEROS  DIGITS SWAP SHOW  EXIT  THEN
  2DUP < 0= IF  DIGITS OVER SHOW  - ZEROS  EXIT  THEN
  DIGITS 2 PICK SHOW  S" ." SHOW  OVER - SWAP DIGITS + SWAP SHOW ;

: SHOWN$ ( F: r -- ) ( -- addr u )
  FDUP FDUP F= 0= IF  FDROP S" NaN" EXIT  THEN
  0 SHOWING !
  FDUP F0< IF  S" -" SHOW  THEN
  FABS FDUP FINITE? 0= IF  FDROP S" Infinity" SHOW  SHOWN SHOWING @ EXIT  THEN
  SHORTEST  OVER DUP 17 > SWAP -3 < OR IF  SCIENTIFIC  ELSE  FIXED  THEN
  SHOWN SHOWING @ ;

0E 0E F/ FCONSTANT NAN
0E FVALUE LOWER
0E FVALUE UPPER
0E FVALUE PART

: HALFWAY ( F: -- r )
  LOWER UPPER F+ 2E F/  FDUP FINITE? IF  EXIT  THEN
  FDROP  LOWER 2E F/ UPPER 2E F/ F+ ;

: BETWEEN ( F: -- r )
  PART F0= LOWER UPPER F= OR IF  LOWER EXIT  THEN
  PART 0.5E F= IF  HALFWAY EXIT  THEN
  PART 0.5E F< IF  LOWER  UPPER LOWER F- PART F*  F+
  ELSE  UPPER  UPPER LOWER F- 1E PART F- F*  F-  THEN
  FDUP FINITE?  LOWER FINITE? 0= OR  UPPER FINITE? 0= OR IF  EXIT  THEN
  FDROP  LOWER 1E PART F- F*  UPPER PART F*  F+ ;

: CHECKED ( addr u -- addr u )  2DUP OVER SWAP MOVE ;

: SORTED ( addr u copy -- copy u )
  DUP >R SWAP DUP >R MOVE  R> R> SWAP  2DUP FSORT ;

: PERCENTILE ( addr u copy -- ) ( F: r1 -- r2 )
  SORTED
  2DUP 1- CELLS + F@  FDUP F= 0= IF  FDROP NAN 2DROP EXIT  THEN
  100E F/ DUP 1- S>F F*  FDUP FLOOR FDUP F>S  F- TO PART
  >R  1- R@ 1+ MIN CELLS OVER + F@ TO UPPER  R> CELLS + F@ TO LOWER
  BETWEEN ;

: FPERCENTILE ( addr u -- ) ( F: r1 -- r2 )
  CHECKED
  DUP 0= IF  -24 S" Requires at least 1 number." THROW$  THEN
  FDUP 0E F>= FDUP 100E F<= AND 0= IF
    -24  FDUP SHOWN$ S" Requires a percentage from 0 to 100, not %s." FORMAT THROW$
  THEN
  DUP ['] PERCENTILE ALLOCATE-EXECUTE ;
\G Leaves the r1th percentile of the u floating-point numbers in the cells starting at addr: the number that r1 percent of them are below, for r1 from 0 to 100.
\G
\G     VECTOR VALUE TIMES
\G     : TIME ( F: r -- )  TIMES FPUSH ;
\G     120E TIME 80E TIME 95E TIME 300E TIME 101E TIME
\G     TIMES CELL+ TIMES @ 90E FPERCENTILE F.  \ 228.
\G
\G 0E leaves the smallest number, 100E the largest, and 50E the median.
\G Between two of the numbers, it goes the right part of the way from one to the other, as NumPy's percentile and PERCENTILE.INC in spreadsheets do.
\G That example falls 60% of the way from 120 to 300.
\G It sorts a copy of the numbers, so they stay in their order, and it leaves NaN if any of them is NaN.
\G
\G It throws exception -24 if u is 0, or if r1 is below 0, above 100, or NaN.
\G
\G FPERCENTILE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: FMEDIAN, HISTOGRAM, FSORT

: FMEDIAN ( addr u -- ) ( F: -- r )  50E FPERCENTILE ;
\G Leaves the median of the u floating-point numbers in the cells starting at addr: the middle one once they're sorted, or halfway between the middle two when u is even.
\G
\G     VECTOR VALUE TIMES
\G     3E TIMES FPUSH  1E TIMES FPUSH  100E TIMES FPUSH  2E TIMES FPUSH
\G     TIMES CELL+ TIMES @ FMEDIAN F.  \ 2.5
\G     TIMES CELL+ TIMES @ FMEAN F.  \ 26.5
\G
\G A few numbers far from the rest, such as the 100 there, move the mean a long way but the median hardly at all, so the median is the better middle for things such as times and prices.
\G It's the same as 50E FPERCENTILE, and as Python's statistics.median.
\G It sorts a copy of the numbers, so they stay in their order, and it leaves NaN if any of them is NaN.
\G
\G It throws exception -24 if u is 0.
\G
\G FMEDIAN isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: FPERCENTILE, FMEAN, FSORT
