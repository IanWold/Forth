This tutorial builds a small web app that keeps count of the birds that visit a garden. It has a page that lists them, a form for adding a sighting, a JSON API for other programs, such as a script that watches a feeder camera, and photos of the birds. Along the way it covers `HTTP-SERVE` and the words that read a request and answer it, templates for the page, and what the server does when something goes wrong. It assumes you've read the [tutorial](Tutorial.md) and the [networking guide](Networking.md), which introduces `HTTP-GET` and `HTTP-SERVE`.

You can type each piece at the prompt as you go. The server runs in a task, so the prompt stays free while it serves, and each step tries the server from the prompt with `HTTP-GET`. A browser at http://localhost:8852 shows the same pages. The whole program is at the end, ready to save in a file.

## The smallest server

`HTTP-SERVE` takes a port and a word, and runs the word for every request that arrives. It keeps the word it was given, so a word defined again later wouldn't change the running server. We'll give it a deferred word instead, which `IS` can point at a new definition while the server runs, so the server can grow without being restarted:

```forth
REQUIRE net
ALSO NET
DEFER GARDEN ( -- )
: OPEN-GARDEN ( -- )  8852 ['] GARDEN HTTP-SERVE ;
TASK WEB  WEB CONSTRUCT
```

`REQUIRE net` loads `HTTP-GET` and the other words that ask a server for a page, which we'll use to try ours. `HTTP-SERVE` is built in, and doesn't need the package.

The first version answers the front page and nothing else. `REQUEST-PATH` leaves the path that the request asked for, and `RESPOND` answers with a body and a status, 200 for a page that's there:

```forth
: HOME ( -- )  REQUEST-PATH S" /" COMPARE 0= IF  S" Our garden's birds" 200 RESPOND  THEN ;
' HOME IS GARDEN
' OPEN-GARDEN WEB START-TASK  PAUSE
```

`PAUSE` gives the task a turn, so the server is listening before we ask it for anything. A word to ask it for a page saves some typing:

```forth
: VISIT ( addr u -- )  S" http://localhost:8852%s" FORMAT HTTP-GET .  2DUP TYPE  DROP FREE THROW ;
S" /" VISIT  \ 200 Our garden's birds
S" /owls" VISIT  \ 404 Not Found
```

`HOME` didn't answer the request for `/owls`, so the server answered it with 404 Not Found. So a word that picks what to do by the path needs no case for the paths it doesn't know.

## Counting birds

A table keeps the count of each kind of bird, with the bird's name as the key. `TABLE+!` adds to what's under a key, starting from 0 for a bird it hasn't seen before:

```forth
TABLE VALUE TALLY
: SEEN ( n addr u -- )  TALLY TABLE+! ;
3 S" robin" SEEN  1 S" wren" SEEN
```

Each bird gets a page of its own, such as `/birds/robin`, that gives its count. `MATCH?` checks the path against a regular expression, and `GROUP` gives the part in brackets, which is the bird's name. A bird that the table doesn't have gets no answer, and so gets 404:

```forth
: BIRD ( addr u -- )  TALLY TABLE@ IF  N>S 200 RESPOND  ELSE  DROP  THEN ;
: PATH? ( addr u -- flag )  REQUEST-PATH COMPARE 0= ;
: ROUTE ( -- )
    S" /" PATH? IF  S" Our garden's birds" 200 RESPOND EXIT  THEN
    REQUEST-PATH S" ^/birds/([a-z ]+)$" MATCH? IF  1 GROUP BIRD  THEN ;
' ROUTE IS GARDEN
```

`IS` points `GARDEN` at the new word, and the next request runs it:

```forth
S" /birds/robin" VISIT  \ 200 3
S" /birds/owl" VISIT  \ 404 Not Found
```

A browser writes a space in a URL as `%20`, and `REQUEST-PATH` decodes it, so `/birds/blue%20tit` asks for the blue tit. `ROUTE` will grow a line for each page we add, which is all the routing this app needs.

## A JSON API

Programs would rather have JSON than a page. `/api/birds` answers with the whole tally as a JSON object, written with the JSON words, and `RESPONSE-HEADER` gives it the Content-Type that says it's JSON, since `RESPOND` says `text/plain` otherwise. `EACH-KEY` runs `TALLIED` on each bird and its count:

```forth
ALSO JSON
VARIABLE OUT
: TALLIED ( addr u n -- )  -ROT OUT JSON-KEY  OUT JSON# ;
: BIRDS-JSON ( -- )
    OUT $FREE  OUT JSON{  TALLY ['] TALLIED EACH-KEY  OUT }JSON
    S" Content-Type: application/json" RESPONSE-HEADER  OUT $@ 200 RESPOND ;
```

Every request shares `OUT`, and each connection has a task of its own, so two requests can be answered at once. That's still safe here, because tasks take turns only where a word waits, and nothing waits between `OUT $FREE` and `RESPOND`, which takes its own copy of the body before it waits to send it. So each answer is built whole before another request gets a turn.

A feeder camera could report what it sees by posting JSON such as `{"bird":"blue tit","count":2}` to `/api/sightings`. `REQUEST-BODY` leaves the body as text, and `S>JSON-EXECUTE` reads it and runs `RECORD` on it. `REQUEST-METHOD` tells a POST, which sends something, from a GET, which only asks, and status 201 says that the sighting was added:

```forth
: RECORD ( json -- )  >R  S" count" R@ JSON@  S" bird" R> JSON$@ SEEN ;
: SIGHTING ( -- )  REQUEST-BODY ['] RECORD S>JSON-EXECUTE  S" Counted" 201 RESPOND ;
: POST? ( -- flag )  REQUEST-METHOD S" POST" COMPARE 0= ;
: ROUTE ( -- )
    S" /" PATH? IF  S" Our garden's birds" 200 RESPOND EXIT  THEN
    S" /api/birds" PATH? IF  BIRDS-JSON EXIT  THEN
    S" /api/sightings" PATH? POST? AND IF  SIGHTING EXIT  THEN
    REQUEST-PATH S" ^/birds/([a-z ]+)$" MATCH? IF  1 GROUP BIRD  THEN ;
' ROUTE IS GARDEN
```

Try it with `HTTP-POST`, and then ask for the tally again:

```forth
S" Content-Type: application/json" HTTP-HEADER
S\" {\"bird\":\"blue tit\",\"count\":2}" S" http://localhost:8852/api/sightings" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 201 Counted
S" /api/birds" VISIT  \ 200 {"robin":3,"wren":1,"blue tit":2}
```

## When something goes wrong

The camera's script won't always send what we expect. Here it sends a bird's name on its own, which isn't JSON:

```forth
S" robin" S" http://localhost:8852/api/sightings" HTTP-POST .  2DUP TYPE  DROP FREE THROW
\ GARDEN: POST /api/sightings: GARDEN: ROUTE: SIGHTING: S>JSON-EXECUTE: Invalid JSON at line 1, column 1: expected a value.
\ 500 Internal Server Error
```

`S>JSON-EXECUTE` threw, and nothing caught it, so the server answered 500 Internal Server Error and wrote the error on standard error. It starts with the task, which is named after the word that `HTTP-SERVE` runs, and the request it was answering, and then the words it went through, from `GARDEN` to `S>JSON-EXECUTE`. Then the server went on serving, as a web server should. Run from a file, the error gives the file and line of each word instead, as an error in any task does.

A 500 says the server is at fault, though, and here it's the request. `CATCH` turns the error into 400 Bad Request, which tells the camera's script to fix what it sends. `ROUTE` calls the `SIGHTING` that was there when `ROUTE` was defined, so it's defined again too, and `IS` points `GARDEN` at the new one:

```forth
: SIGHTING ( -- )
    REQUEST-BODY ['] RECORD ['] S>JSON-EXECUTE CATCH IF
        2DROP DROP  S\" Requires JSON such as {\"bird\":\"wren\",\"count\":1}" 400 RESPOND EXIT
    THEN
    S" Counted" 201 RESPOND ;
: ROUTE ( -- )
    S" /" PATH? IF  S" Our garden's birds" 200 RESPOND EXIT  THEN
    S" /api/birds" PATH? IF  BIRDS-JSON EXIT  THEN
    S" /api/sightings" PATH? POST? AND IF  SIGHTING EXIT  THEN
    REQUEST-PATH S" ^/birds/([a-z ]+)$" MATCH? IF  1 GROUP BIRD  THEN ;
' ROUTE IS GARDEN
S" robin" S" http://localhost:8852/api/sightings" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 400 Requires JSON such as {"bird":"wren","count":1}
```

That's the pattern for every change from here on: define the new word, then `ROUTE` again, then point `GARDEN` at it.

## A page

The front page should list the birds. A template, made with `TEMPLATE-FILE`, keeps the page's HTML in a file that reads as the page will look, with Forth between `{{` and `}}` where the counts go. Save this as `garden.html`:

```html garden.html
<!DOCTYPE html>
<html>
<head>
  <title>Our garden's birds</title>
  <link rel="stylesheet" href="/garden.css">
</head>
<body>
  <h1>Our garden's birds</h1>
  <ul>
{{ TALLY ROW EACH-KEY }}
  </ul>
  <form method="post" action="/sightings">
    <input name="bird" placeholder="Bird">
    <input name="count" type="number" value="1">
    <button>Add</button>
  </form>
</body>
</html>
```

The names in the tally came from outside, and a name such as `<script>` mustn't end up in the page as HTML. With `HTML-ESCAPE` set, a template escapes what its code prints, while its own text prints as it is. `ROW` is a template for one line of the list, which `EACH-KEY` runs for each bird, and it has to exist before the page's template, which uses it:

```forth
TRUE TO HTML-ESCAPE
S\"     <li>{{ -ROT TYPE }}: {{ N>S TYPE }}</li>\n" TEMPLATE CONSTANT ROW
S" garden.html" TEMPLATE-FILE CONSTANT HOME-PAGE
```

A template prints, so `>STRING-EXECUTE` collects what it prints into a string for `RESPOND`. The string is ours to give back, and `FREE-LATER` gives it back when the request ends, even if something throws first, since each request is a scope of its own:

```forth
: HOME ( -- )
    S" Content-Type: text/html; charset=utf-8" RESPONSE-HEADER
    HOME-PAGE >STRING-EXECUTE  OVER FREE-LATER DROP  200 RESPOND ;
: ROUTE ( -- )
    S" /" PATH? IF  HOME EXIT  THEN
    S" /api/birds" PATH? IF  BIRDS-JSON EXIT  THEN
    S" /api/sightings" PATH? POST? AND IF  SIGHTING EXIT  THEN
    REQUEST-PATH S" ^/birds/([a-z ]+)$" MATCH? IF  1 GROUP BIRD  THEN ;
' ROUTE IS GARDEN
1 S" <script>" SEEN
S" /" VISIT
\ 200 <!DOCTYPE html>
\ <html>
\ <head>
\ <title>Our garden's birds</title>
\ <link rel="stylesheet" href="/garden.css">
\ </head>
\ <body>
\ <h1>Our garden's birds</h1>
\ <ul>
\ <li>robin: 3</li>
\ <li>wren: 1</li>
\ <li>blue tit: 2</li>
\ <li>&lt;script&gt;: 1</li>
\ </ul>
\ <form method="post" action="/sightings">
\ <input name="bird" placeholder="Bird">
\ <input name="count" type="number" value="1">
\ <button>Add</button>
\ </form>
\ </body>
\ </html>
```

The `<script>` bird came out as text, which is what escaping is for. The lines with nothing but a block on them, such as the one with `EACH-KEY`, don't print a line of their own, so the list comes out as tidy as the file. We'll leave the `<script>` bird in the tally, as a reminder.

## A form

The page's form posts the bird and the count to `/sightings`. A browser sends a form as `application/x-www-form-urlencoded`, and `REQUEST-FORM` reads a field of it by name, decoded, so `song+thrush` is `song thrush`. A name has to be lowercase letters and spaces, as in the paths of the birds' pages, and the count a number, or the request gets 400:

```forth
: BIRD-NAME? ( addr u -- flag )  S" ^[a-z ]+$" MATCH? ;
: ADD-SIGHTING ( -- )
    S" bird" REQUEST-FORM BIRD-NAME? 0=  S" count" REQUEST-FORM S>N? 0=  ROT OR IF
        DROP  S" Requires a bird and a count" 400 RESPOND EXIT
    THEN
    S" bird" REQUEST-FORM SEEN  S" Location: /" RESPONSE-HEADER  S" " 303 RESPOND ;
```

After a form, a site sends the browser back to a page with status 303 See Other and a Location header, rather than answering with a page. Otherwise reloading the page would post the form again, and count the birds twice. `ROUTE` gets a line for it:

```forth
: ROUTE ( -- )
    S" /" PATH? IF  HOME EXIT  THEN
    S" /sightings" PATH? POST? AND IF  ADD-SIGHTING EXIT  THEN
    S" /api/birds" PATH? IF  BIRDS-JSON EXIT  THEN
    S" /api/sightings" PATH? POST? AND IF  SIGHTING EXIT  THEN
    REQUEST-PATH S" ^/birds/([a-z ]+)$" MATCH? IF  1 GROUP BIRD  THEN ;
' ROUTE IS GARDEN
```

`HTTP-POST` follows the 303 to the front page, as a browser does, so the status it leaves is the page's:

```forth
S" Content-Type: application/x-www-form-urlencoded" HTTP-HEADER
S" bird=song+thrush&count=1" S" http://localhost:8852/sightings" HTTP-POST .  DROP FREE THROW  \ 200
S" /birds/song%20thrush" VISIT  \ 200 1
S" Content-Type: application/x-www-form-urlencoded" HTTP-HEADER
S" bird=Owl!&count=lots" S" http://localhost:8852/sightings" HTTP-POST .  2DUP TYPE  DROP FREE THROW  \ 400 Requires a bird and a count
```

## Photos

A bird's page could do with a photo. A form that uploads a file is sent as `multipart/form-data`, and `SAVE-UPLOAD` saves the file from one of its fields, byte for byte. Each bird's photo goes in a `photos` folder, named after the bird. The name comes from the form, so it's checked with `BIRD-NAME?` first, which keeps a name such as `../garden` from saving a file anywhere else:

```forth
S" photos" MAKE-DIR THROW
: PHOTO-FILE ( addr u -- addr2 u2 )  S" photos/%s.jpg" FORMAT ;
: ADD-PHOTO ( -- )
    S" bird" REQUEST-FORM 2DUP BIRD-NAME? 0= IF  2DROP  S" Requires a bird" 400 RESPOND EXIT  THEN
    S" photo" 2SWAP PHOTO-FILE SAVE-UPLOAD THROW
    S" Location: /" RESPONSE-HEADER  S" " 303 RESPOND ;
```

`RESPOND-FILE` answers with a file, and gives it a Content-Type from its extension, `image/jpeg` here. The path of a photo is checked with the same pattern as a bird's page, so `RESPOND-FILE` only ever sees a name made of lowercase letters and spaces:

```forth
: ROUTE ( -- )
    S" /" PATH? IF  HOME EXIT  THEN
    S" /sightings" PATH? POST? AND IF  ADD-SIGHTING EXIT  THEN
    S" /photos" PATH? POST? AND IF  ADD-PHOTO EXIT  THEN
    S" /api/birds" PATH? IF  BIRDS-JSON EXIT  THEN
    S" /api/sightings" PATH? POST? AND IF  SIGHTING EXIT  THEN
    REQUEST-PATH S" ^/birds/([a-z ]+)$" MATCH? IF  1 GROUP BIRD EXIT  THEN
    REQUEST-PATH S" ^/photos/([a-z ]+)\.jpg$" MATCH? IF  1 GROUP PHOTO-FILE RESPOND-FILE  THEN ;
' ROUTE IS GARDEN
```

A photo from a phone is several megabytes, and the server refuses a body longer than `REQUEST-LIMIT`, which is 1 MiB at first, with 413 Content Too Large. The limit keeps a client from making the server hold more in memory than it expects, so we'll raise it only as far as photos need:

```forth
20 1024 * 1024 * TO REQUEST-LIMIT
```

A browser would send the form from a page with `<form method="post" action="/photos" enctype="multipart/form-data">`. From the prompt, we can send what the browser would, with a few words standing in for the picture:

```forth
S" Content-Type: multipart/form-data; boundary=FEEDER" HTTP-HEADER
S\" --FEEDER\mContent-Disposition: form-data; name=\"bird\"\m\mrobin\m--FEEDER\mContent-Disposition: form-data; name=\"photo\"; filename=\"IMG_0042.jpg\"\mContent-Type: image/jpeg\m\m(a picture of a robin)\m--FEEDER--\m"
S" http://localhost:8852/photos" HTTP-POST .  DROP FREE THROW  \ 200
S" /photos/robin.jpg" VISIT  \ 200 (a picture of a robin)
S" Content-Type" HTTP-HEADER@ TYPE  \ image/jpeg
```

`RESPOND-FILE` opens the name it's given, as `OPEN-FILE` does, so `ROUTE` decides which files it serves. A request can't climb out of `photos` with `..`, since `HTTP-SERVE` sends a request for a path such as `/photos/../garden.fth` to the cleaned path, `/garden.fth`, before `GARDEN` sees it, and no route serves that. `%2F` is a `/` once it's decoded, so writing the slashes that way doesn't get past it:

```forth
S" /photos/..%2Fgarden.fth" VISIT  \ 404 Not Found
```

The pattern does the rest, since it only lets through photos named with lowercase letters and spaces.

## A style sheet

The page links to `/garden.css`. Save this as `garden.css`:

```css garden.css
body { font-family: sans-serif; margin: 2em auto; max-width: 30em; }
li { padding: 0.2em 0; }
```

`RESPOND-FILE` serves it with `text/css` as its Content-Type, which a browser needs before it uses a style sheet:

```forth
: ROUTE ( -- )
    S" /" PATH? IF  HOME EXIT  THEN
    S" /garden.css" PATH? IF  S" garden.css" RESPOND-FILE EXIT  THEN
    S" /sightings" PATH? POST? AND IF  ADD-SIGHTING EXIT  THEN
    S" /photos" PATH? POST? AND IF  ADD-PHOTO EXIT  THEN
    S" /api/birds" PATH? IF  BIRDS-JSON EXIT  THEN
    S" /api/sightings" PATH? POST? AND IF  SIGHTING EXIT  THEN
    REQUEST-PATH S" ^/birds/([a-z ]+)$" MATCH? IF  1 GROUP BIRD EXIT  THEN
    REQUEST-PATH S" ^/photos/([a-z ]+)\.jpg$" MATCH? IF  1 GROUP PHOTO-FILE RESPOND-FILE  THEN ;
' ROUTE IS GARDEN
S" /garden.css" VISIT
\ 200 body { font-family: sans-serif; margin: 2em auto; max-width: 30em; }
\ li { padding: 0.2em 0; }
S" Content-Type" HTTP-HEADER@ TYPE  \ text/css; charset=utf-8
```

## Logging

A server that runs for weeks needs a record of what it was asked. `LOG-INFO` writes a line on standard error with the time, and `LOG-FIELD` adds a value with a key to the next line. A word around `ROUTE` logs every request before answering it:

```forth
: LOGGED ( -- )  REQUEST-PATH S" path" LOG-FIELD  REQUEST-METHOD LOG-INFO  ROUTE ;
' LOGGED IS GARDEN
S" /birds/wren" VISIT
\ 2026-12-14T09:30:00Z INFO GET task=GARDEN path=/birds/wren
\ 200 1
```

The task field is the connection's task, which is named after the word that `HTTP-SERVE` runs. `LOG-JSON` writes the lines as JSON instead, for a service that collects logs.

That's the whole app. `KILL` stops the server:

```forth
WEB KILL
```

Killing the task cancels the requests the server is answering too, and their scopes run, so the strings that `FREE-LATER` registered are given back.

## The whole program

Here's the app as a program. It serves in the main task, so it runs until Ctrl+C stops it, and needs neither the task nor the deferred word. Save it as `garden.fth`, beside `garden.html` and `garden.css`:

```forth garden.fth
ALSO NET  ALSO JSON

TABLE VALUE TALLY
VARIABLE OUT

: SEEN ( n addr u -- )  TALLY TABLE+! ;
: PATH? ( addr u -- flag )  REQUEST-PATH COMPARE 0= ;
: POST? ( -- flag )  REQUEST-METHOD S" POST" COMPARE 0= ;
: BIRD-NAME? ( addr u -- flag )  S" ^[a-z ]+$" MATCH? ;
: PHOTO-FILE ( addr u -- addr2 u2 )  S" photos/%s.jpg" FORMAT ;

TRUE TO HTML-ESCAPE
S\"     <li>{{ -ROT TYPE }}: {{ N>S TYPE }}</li>\n" TEMPLATE CONSTANT ROW
S" garden.html" TEMPLATE-FILE CONSTANT HOME-PAGE

: HOME ( -- )
    S" Content-Type: text/html; charset=utf-8" RESPONSE-HEADER
    HOME-PAGE >STRING-EXECUTE  OVER FREE-LATER DROP  200 RESPOND ;

: BIRD ( addr u -- )  TALLY TABLE@ IF  N>S 200 RESPOND  ELSE  DROP  THEN ;

: ADD-SIGHTING ( -- )
    S" bird" REQUEST-FORM BIRD-NAME? 0=  S" count" REQUEST-FORM S>N? 0=  ROT OR IF
        DROP  S" Requires a bird and a count" 400 RESPOND EXIT
    THEN
    S" bird" REQUEST-FORM SEEN  S" Location: /" RESPONSE-HEADER  S" " 303 RESPOND ;

: ADD-PHOTO ( -- )
    S" bird" REQUEST-FORM 2DUP BIRD-NAME? 0= IF  2DROP  S" Requires a bird" 400 RESPOND EXIT  THEN
    S" photo" 2SWAP PHOTO-FILE SAVE-UPLOAD THROW
    S" Location: /" RESPONSE-HEADER  S" " 303 RESPOND ;

: TALLIED ( addr u n -- )  -ROT OUT JSON-KEY  OUT JSON# ;
: BIRDS-JSON ( -- )
    OUT $FREE  OUT JSON{  TALLY ['] TALLIED EACH-KEY  OUT }JSON
    S" Content-Type: application/json" RESPONSE-HEADER  OUT $@ 200 RESPOND ;

: RECORD ( json -- )  >R  S" count" R@ JSON@  S" bird" R> JSON$@ SEEN ;
: SIGHTING ( -- )
    REQUEST-BODY ['] RECORD ['] S>JSON-EXECUTE CATCH IF
        2DROP DROP  S\" Requires JSON such as {\"bird\":\"wren\",\"count\":1}" 400 RESPOND EXIT
    THEN
    S" Counted" 201 RESPOND ;

: ROUTE ( -- )
    S" /" PATH? IF  HOME EXIT  THEN
    S" /garden.css" PATH? IF  S" garden.css" RESPOND-FILE EXIT  THEN
    S" /sightings" PATH? POST? AND IF  ADD-SIGHTING EXIT  THEN
    S" /photos" PATH? POST? AND IF  ADD-PHOTO EXIT  THEN
    S" /api/birds" PATH? IF  BIRDS-JSON EXIT  THEN
    S" /api/sightings" PATH? POST? AND IF  SIGHTING EXIT  THEN
    REQUEST-PATH S" ^/birds/([a-z ]+)$" MATCH? IF  1 GROUP BIRD EXIT  THEN
    REQUEST-PATH S" ^/photos/([a-z ]+)\.jpg$" MATCH? IF  1 GROUP PHOTO-FILE RESPOND-FILE  THEN ;

: GARDEN ( -- )  REQUEST-PATH S" path" LOG-FIELD  REQUEST-METHOD LOG-INFO  ROUTE ;

S" photos" MAKE-DIR THROW
20 1024 * 1024 * TO REQUEST-LIMIT
S" Listening on http://localhost:8852" LOG-INFO
8852 ' GARDEN HTTP-SERVE
```

Run it with `ians-forth garden.fth`, and open http://localhost:8852 in a browser. Add a few birds with the form, and they're on the page. The tally lives in memory, so it starts empty each time the program does.

## Making it your own

Here are a few ways to take the app further:

- Keep the tally between runs: write it to a file as JSON after each sighting, with the same words as `BIRDS-JSON`, and read it back with `S>JSON` when the program starts.
- Answer 405 Method Not Allowed, with an Allow header, for a GET of `/sightings`, rather than 404.
- Show each bird's photo on its page, with a template of its own, and add an upload form to the front page.
- Serve it to the world behind Caddy or nginx, which add HTTPS, since `HTTP-SERVE` only speaks plain HTTP.
- Add a page that lists the birds in order of their counts, with `SORT-TABLE`.
