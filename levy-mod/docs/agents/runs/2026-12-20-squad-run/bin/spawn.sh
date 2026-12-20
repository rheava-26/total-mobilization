#!/usr/bin/env bash
# spawn.sh : bind the six agent bodies (fresh, default start kit); looks from COOP.md for a1-a5, a6 rolled
B=/home/user/r1220/bin/admin.sh
ap() { echo "{\"gender\":\"$1\",\"skin_variant\":$2,\"hair\":$3,\"hair_color\":\"$4\",\"shirt_color\":\"$5\",\"undershirt_color\":\"$6\",\"pants_color\":\"$7\",\"shoe_color\":\"$8\"}"; }
$B spawn_agent "{\"id\":\"a1\",\"name\":\"Pvt. Ada\",\"start_kit\":true,\"appearance\":$(ap female 4 8 '#5a2a1c' '#5f6b3a' '#2f8f8a' '#6b4a2f' '#2b2b2b')}"; echo
$B spawn_agent "{\"id\":\"a2\",\"name\":\"Pvt. Montiago\",\"start_kit\":true,\"appearance\":$(ap male 0 1 '#3a2a1c' '#6f6a58' '#9a9482' '#54503f' '#403224')}"; echo
$B spawn_agent "{\"id\":\"a3\",\"name\":\"Pvt. Calypso\",\"start_kit\":true,\"appearance\":$(ap female 5 11 '#3a2a1c' '#6e6a5a' '#8a8672' '#4f4a40' '#3b2f26')}"; echo
$B spawn_agent "{\"id\":\"a4\",\"name\":\"Pvt. Jeremy\",\"start_kit\":true,\"appearance\":$(ap male 1 3 '#6e4628' '#8a8f95' '#aab0b5' '#5f646a' '#3a3d40')}"; echo
$B spawn_agent "{\"id\":\"a5\",\"name\":\"Pvt. Sydney\",\"start_kit\":true,\"appearance\":$(ap female 6 10 '#96643a' '#7a7a4a' '#b59a6a' '#8c7a55' '#4a3a2a')}"; echo
$B spawn_agent '{"id":"a6","name":"Pvt. Belle","start_kit":true}'; echo
