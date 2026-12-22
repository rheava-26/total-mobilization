#!/usr/bin/env bash
# [AgentLink] lab: boots a headless tModLoader server in agent mode on a copy of ShipWorld and runs the Python test client against the HTTP link.
#   agentlink_lab.sh [-b] [-t 08|10]
#     -b  build Levy first (into the lab's private save)
#   AL_ONLY_E2E=1 runs only the real-body section; AL_ONLY_INPUT=1 only the input checks (held jump, dig hold, drop, give); AL_ONLY_CRAFT=1 only the craft checks (torches, rope, drops, motion, veins); AL_ONLY_PLAYER=1 only the agent-player checks (attach and Levy orders, the player box, status people block, action end events, chest memory); AL_ONLY_RESPAWN=1 only the respawn checks (spawn spread, safe respawn, the dig warning); AL_ONLY_COMPANION=1 only the companion checks (finds, people, emotes, check-in, prompt, loot detours).; AL_ONLY_SYS=1 runs only the agentsys checks (see agentlink_test.py --only-sys); AL_ONLY_STORE=1 only the store checks (Magic Storage, shops, the shared map); AL_ONLY_MISSION=1 only mission control (three agents; AL_MISSION_SHOT=DIR screenshots the page, AL_ENV=LEVY_AGENT_EXPERIMENT=1 adds the experiment tools, AL_MISSION_HOLD=s waits before the shots).
#   AL_ONLY_PLACEFIX=1 runs only the placefix checks (placement spots and refusals, give by name, wait, bounds, vein drops, shelter; AL_PLACEFIX=place,wait,... picks groups).
#   AL_MODS (tML 08; AL_MODS10 for 10) is the mod list, default Levy: AL_MODS=SerousCommonLib,MagicStorage,Levy loads Magic Storage for the store checks (both are copied into the lab save).; AL_ONLY_OVERLAP=1 runs only the overlap checks (Levy systems against agent actions, OVERLAP_AUDIT.md).; AL_ONLY_PARITY2=1 runs only the parity2 checks (an agent body against a player's rules, PARITY_AUDIT.md; AL_MOVE_ARGS="--p2-only lava,mana" picks groups).; AL_ONLY_MOVE=1 runs the movement course and the real-terrain sample (results in run08/move_results.jsonl; AL_MOVE_ARGS="--move-part course --move-only plat_pit,flat --move-pairs 24 --move-seed 7").; AL_ONLY_REALMOVE=1 replays real agents' movement calls (tools/agents/realmoves/REALMOVES.md; AL_WORLD=<the run's .wld>, AL_MOVE_ARGS="--rm-run seg1"; results in run08/realmove_results.jsonl).
# Ports: tML on $AL_TML_PORT (9230), the agent link on $AL_PORT (9330). Lab root $AL_LAB (/home/user/lab/agentlink).
# Only processes this script starts are killed (tmlboot.sh owns the server's process group).
set -u
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SHIP="$HERE/../ship"
. "$SHIP/env.sh"
AL_LAB=${AL_LAB:-/home/user/lab/agentlink}; AL_TML_PORT=${AL_TML_PORT:-9230}; AL_PORT=${AL_PORT:-9330}
TC=08; BUILD=0
while getopts "bt:" o; do case $o in b) BUILD=1;; t) TC=$OPTARG;; *) exit 64;; esac; done
SAVE=$AL_LAB/save$TC; BASE=$([ "$TC" = 10 ] && echo "$TML10" || echo "$TML08")
mkdir -p "$SAVE/Mods"
# third-party tmods the build (weak references) and the Calamity boot need, copied (never linked) from the shared saves once
if [ "$TC" = 10 ]; then SRC_MODS=$SAVE10/Mods; NEED="MagicStorage SerousCommonLib ThoriumMod CalamityMod CalamityModMusic"; else SRC_MODS=$SAVE08/Mods; NEED="MagicStorage SerousCommonLib ThoriumMod"; fi
for m in $NEED; do [ -f "$SAVE/Mods/$m.tmod" ] || copy_fresh "$SRC_MODS/$m.tmod" "$SAVE/Mods/$m.tmod"; done
if [ "$BUILD" = 1 ]; then bash "$SHIP/build_mod.sh" -t "$TC" -s "$SAVE" Levy | tail -3 || exit 1; fi
[ -f "$SAVE/Mods/Levy.tmod" ] || { echo "no $SAVE/Mods/Levy.tmod (run with -b)"; exit 1; }
RUN=$AL_LAB/run$TC; rm -rf "$RUN"; mkdir -p "$RUN"
[ -f "$AL_LAB/tml$TC/tModLoader.dll" ] || { mkdir -p "$AL_LAB/tml$TC"; cp -a "$BASE/." "$AL_LAB/tml$TC/"; }
rm -rf "$AL_LAB/tml$TC/tModLoader-Logs"
WORLD_SRC=${AL_WORLD:-/home/user/lab/shipworld/world/ShipWorld.wld}
cp -f "$WORLD_SRC" "$RUN/ShipWorld.wld"
[ -n "${AL_WORLD:-}" ] && [ -f "${WORLD_SRC%.wld}.twld" ] && cp -f "${WORLD_SRC%.wld}.twld" "$RUN/ShipWorld.twld"   # a run's own world keeps its mod data (AL_WORLD only)
MODS=${AL_MODS:-Levy}; [ "$TC" = 10 ] && MODS=${AL_MODS10:-CalamityModMusic,CalamityMod,Levy}
ADMIN=lab-admin-$(date +%s%N | sha256sum | cut -c1-24)
LOG=$AL_LAB/tml$TC/tModLoader-Logs/server.log
ENVS="LEVY_AGENTMODE=1 LEVY_AGENTLINK_LAB=1 LEVY_AGENT_PORT=$AL_PORT LEVY_AGENT_ADMIN_TOKEN=$ADMIN LEVY_AGENT_DIR=$RUN/out LEVY_AGENT_REPORT_MIN=0.05 LEVY_AGENT_PAUSE_ON=hp_low LEVY_AGENT_PAUSE_TIMEOUT=60 LEVY_AGENT_RECORD=1 LEVY_AGENT_MAP_MIN=0.5 LEVY_AGENT_CHECKIN_MIN=0 LEVY_AGENT_CHAT_BURST=${AL_BURST:-1.5} ${AL_ENV:-} ${AL_COOP_NOSELF:+LEVY_AGENT_SELFSTEP=0}"
echo "== agentlink lab: tML $TC, mods $MODS, tML port $AL_TML_PORT, link port $AL_PORT =="
bash "$SHIP/tmlboot.sh" -i "$AL_LAB/tml$TC" -s "$SAVE" -m "$MODS" -w "$RUN/ShipWorld.wld" -p "$AL_TML_PORT" -e "$ENVS" \
    -x '\[AgentLink\] self-check pass=' -q 3 -t "${AL_TIMEOUT:-2400}" > "$RUN/boot.out" 2>&1 &
BOOT=$!
# wait for the lab scene to be ready, then run the client
for i in $(seq 1 400); do grep -q '\[AgentLink\] lab ready' "$LOG" 2>/dev/null && break; kill -0 $BOOT 2>/dev/null || break; sleep 1; done
if grep -q '\[AgentLink\] lab ready' "$LOG" 2>/dev/null; then
  python3 -I "$HERE/agentlink_test.py" ${AL_ONLY_E2E:+--only-e2e} ${AL_ONLY_COOP:+--only-coop} ${AL_ONLY_SP:+--only-sp} ${AL_COOP_NOSELF:+--coop-noself} ${AL_ONLY_INPUT:+--only-input} ${AL_ONLY_CRAFT:+--only-craft} ${AL_ONLY_AGENTFIX:+--only-agentfix} ${AL_ONLY_RESPAWN:+--only-respawn} ${AL_ONLY_COMPANION:+--only-companion} ${AL_ONLY_MINE:+--only-mine} ${AL_ONLY_PLACEFIX:+--only-placefix} ${AL_ONLY_PLAYER:+--only-player} ${AL_ONLY_SYS:+--only-sys} ${AL_ONLY_STORE:+--only-store} ${AL_ONLY_MOVE:+--only-move} ${AL_ONLY_OVERLAP:+--only-overlap} ${AL_ONLY_PARITY2:+--only-parity2} ${AL_ONLY_REALMOVE:+--only-realmove} ${AL_ONLY_MISSION:+--only-mission} ${AL_MISSION_SHOT:+--mission-shot $AL_MISSION_SHOT} ${AL_MISSION_HOLD:+--mission-hold $AL_MISSION_HOLD} ${AL_MOVE_ARGS:-} --tml-port "$AL_TML_PORT" --url "http://127.0.0.1:$AL_PORT" --admin "$ADMIN" --out "$RUN" 2>&1 | tee "$RUN/client.out"
else
  echo "server never reported 'lab ready'"; tail -30 "$AL_LAB/tml$TC/boot.out"
fi
grep -q '\[AgentLink\] self-check pass=' "$LOG" 2>/dev/null || { echo "no summary line: stopping the server"; kill $BOOT 2>/dev/null; }
wait $BOOT; echo "boot rc=$?"
echo "---- [AgentLink] lines ----"
grep -F '[AgentLink]' "$LOG" | sed -E 's/^\[[^]]*\] \[[^]]*\] //' | cut -c1-400
echo "exceptions: $(grep -c -E -i "$EXC_RE" "$LOG")"; grep -E -i "$EXC_RE" "$LOG" | head -5 | cut -c1-300
cp -f "$LOG" "$RUN/server.log" 2>/dev/null
# bulky intermediates
rm -f "$RUN/ShipWorld.wld" "$RUN/ShipWorld.wld.bak" "$RUN/ShipWorld.twld"
