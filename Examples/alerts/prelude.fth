INTERFACE
    SELECTOR NAME ( station -- addr u )
    SELECTOR TEMPERATURE ( station -- celsius )
    SELECTOR HUMIDITY ( station -- percent )
    SELECTOR WIND ( station -- kph )
    SELECTOR FORECAST ( station -- celsius )
END-INTERFACE STATION

BEGIN-IMPLEMENTATION SENSOR
    STATION IMPLEMENTATION
    : NAME ( sensor -- addr u )  SENSOR-NAME ;
    : TEMPERATURE ( sensor -- celsius )  SENSOR-TEMPERATURE ;
    : HUMIDITY ( sensor -- percent )  SENSOR-HUMIDITY ;
    : WIND ( sensor -- kph )  SENSOR-WIND ;
    : FORECAST ( sensor -- celsius )  SENSOR-FORECAST ;
END-IMPLEMENTATION

1 CONSTANT NOTICE
2 CONSTANT WARNING
3 CONSTANT DANGER
