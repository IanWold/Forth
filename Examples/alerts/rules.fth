: FROST ( station -- )
    TEMPERATURE 1 < IF  S" Frost is likely." WARNING ALERT  THEN ;

: GALE ( station -- )
    WIND 62 >= IF  S" Gale-force wind." DANGER ALERT  THEN ;

: MUGGY ( station -- )
    DUP HUMIDITY 85 >  SWAP TEMPERATURE 25 >  AND IF  S" Hot and humid." NOTICE ALERT  THEN ;

: FROST-TOMORROW ( station -- )
    FORECAST 1 < IF  S" Frost is forecast for tomorrow." NOTICE ALERT  THEN ;

' FROST RULE  ' GALE RULE  ' MUGGY RULE  ' FROST-TOMORROW RULE
