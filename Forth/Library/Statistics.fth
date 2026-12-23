\ Exports: FMEAN FPERCENTILE FMEDIAN

: SOME ( addr u -- addr u )
    ?REGION  DUP 0= IF  -24 S" Requires at least 1 number." THROW$  THEN ;

: FMEAN ( addr u -- ) ( F: -- r )  SOME TUCK FSUM S>F F/ ;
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

: NAN? ( F: r -- ) ( -- flag )  FDUP F= 0= ;
: FINITE? ( F: r -- ) ( -- flag )  FDUP F- F0= ;

0E 0E F/ FCONSTANT NAN

: HALFWAY ( F: r1 r2 -- r3 )
    FOVER FOVER F+ 2E F/  FDUP FINITE? IF  FSWAP FDROP FSWAP FDROP EXIT  THEN
    FDROP  2E F/ FSWAP 2E F/ F+ ;

: WEIGHTED ( a-addr1 a-addr2 -- ) ( F: r1 -- r2 )
    {: lower upper :}
    1E FOVER F- lower F@ F*  FSWAP upper F@ F*  F+ ;

: STEP ( a-addr1 a-addr2 -- ) ( F: r1 -- r2 )
    {: lower upper :}
    FDUP 0.5E F< IF  upper F@ lower F@ F- F*  lower F@ F+
    ELSE  1E FSWAP F-  upper F@ lower F@ F- F*  upper F@ FSWAP F-  THEN ;

: BETWEEN ( a-addr1 a-addr2 -- ) ( F: r1 -- r2 )
    {: lower upper :}
    FDUP F0=  lower F@ upper F@ F=  OR IF  FDROP lower F@ EXIT  THEN
    FDUP 0.5E F= IF  FDROP lower F@ upper F@ HALFWAY EXIT  THEN
    FDUP lower upper STEP
    FDUP FINITE?  lower F@ FINITE? 0= OR  upper F@ FINITE? 0= OR IF  FSWAP FDROP EXIT  THEN
    FDROP lower upper WEIGHTED ;

: PERCENTILE ( addr u a-addr -- ) ( F: r1 -- r2 )
    {: numbers u copy | last :}
    copy u 1- FLOATS + TO last
    numbers copy u MOVE  copy u FSORT
    last F@ NAN? IF  FDROP NAN EXIT  THEN
    100E F/ u 1- S>F F*  FDUP FLOOR FDUP F>S F-
    FLOATS copy +  DUP FLOAT+ last MIN  BETWEEN ;

: FPERCENTILE ( addr u -- ) ( F: r1 -- r2 )
    SOME
    FDUP 0E F>= FDUP 100E F<= AND 0= IF
        -24  S" Requires a percentage from 0 to 100, not %r." FORMAT THROW$
    THEN
    DUP FLOATS ['] PERCENTILE ALLOCATE-EXECUTE ;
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
