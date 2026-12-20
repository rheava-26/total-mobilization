#!/usr/bin/env bash
# admin.sh PATH [JSON]  : POST to the run's admin link
curl -s -m 30 -X POST -H "Authorization: Bearer $(cat /home/user/r1220/run/admin.token)" -H 'Content-Type: application/json' -d "${2:-{\}}" http://127.0.0.1:9521/admin/$1
