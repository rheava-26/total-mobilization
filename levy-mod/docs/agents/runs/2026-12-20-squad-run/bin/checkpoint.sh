#!/usr/bin/env bash
# checkpoint.sh SEG : save the world, copy the run data into the repo (gzip), commit, push
set -u
SEG=$1; R=/home/user/r1220; RUN=$R/run; RD=$(ls -d $RUN/out/run-* | tail -1); RUNS=$(ls -d $RUN/out/run-*)
REPO=/home/user/total-mobilization; D=$REPO/levy-mod/docs/agents/runs/2026-12-20-squad-run; mkdir -p $D/world $D/transcripts $D/logs
n0=$(grep -c "Saving world\|Backing up" $RUN/logs/server.console)
echo save > $RUN/stdin.fifo
for i in $(seq 1 120); do n=$(grep -c "Saving world\|Backing up" $RUN/logs/server.console); [ "$n" -gt "$n0" ] && break; sleep 1; done
sleep 20   # let the .twld finish
cp -f $RUN/world/levy-squad-01.wld $RUN/world/levy-squad-01.twld $D/world/
for X in $RUNS; do b=$(basename $X); mkdir -p $D/$b/maps $D/$b/notes; gzip -c $X/run.jsonl > $D/$b/run.jsonl.gz; gzip -c $X/view.jsonl > $D/$b/view.jsonl.gz
  cp -r $X/notes/. $D/$b/notes/ 2>/dev/null; [ -d $X/feedback ] && mkdir -p $D/$b/feedback && cp -r $X/feedback/. $D/$b/feedback/
  ls $X/maps/*.png | awk 'NR%10==1' | while read f; do cp --update=none "$f" $D/$b/maps/; done; cp -f "$(ls $X/maps/*.png | tail -1)" $D/$b/maps/; done
for h in $RUN/agenthome/levy-agent-*; do id=$(basename $h | sed 's/levy-agent-\(a[0-9]\).*/\1/'); T=$D/transcripts/$id/$(basename $h); mkdir -p $T
  cp -f $h/supervisor.log $T/ 2>/dev/null; cp -f $h/*.result.json $T/ 2>/dev/null
  for s in $h/session-*.stream.jsonl; do gzip -c "$s" > $T/$(basename $s).gz; done; done
  [ -d $RUN/out/routines ] && mkdir -p $D/routines && cp -f $RUN/out/routines/* $D/routines/ 2>/dev/null
gzip -c $R/tml/tModLoader-Logs/server.log > $D/logs/server.log.gz; gzip -c $RUN/logs/server.console > $D/logs/server.console.gz
cp -f $RUN/perf.jsonl $D/perf.jsonl; cp -f $RUN/agents/*.stderr $D/logs/ 2>/dev/null
for X in $RUNS; do python3 -I $R/bin/digest.py $X $RUN/perf.jsonl > $D/digest-seg$SEG-$(basename $X).json; done
cp -f $R/bin/*.sh $R/bin/*.py $D/ 2>/dev/null; mkdir -p $D/bin; mv $D/*.sh $D/*.py $D/bin/ 2>/dev/null
# splice the observer's log into the run doc's Observer log section (everything after the marker is rebuilt)
python3 -I - $REPO/levy-mod/docs/agents/runs/2026-12-20-squad-run.md $RUN/observer-log.md <<'PY'
import sys, os
doc, log = sys.argv[1], sys.argv[2]; m = "<!-- observer log: rebuilt from the observer's own log at each checkpoint; nothing below is edited by hand -->"
s = open(doc).read(); head = s.split(m)[0].rstrip() + "\n\n## Observer log\n" + m + "\n"
open(doc, 'w').write(head + (open(log).read() if os.path.exists(log) else "\n(no entries yet)\n"))
PY
cp -f $RUN/observer-log.md $D/observer-log.md 2>/dev/null; cp -rf $RUN/observer-work/. $D/observer-work/ 2>/dev/null
du -sh $D
cd $REPO && git add -A levy-mod/docs/agents/runs/2026-12-20-squad-run levy-mod/docs/agents/runs/2026-12-20-squad-run.md 2>/dev/null
git commit -qm "Squad run 12-20: segment $SEG data (world, run.jsonl, transcripts, logs, perf)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01QKZziVb146pFyiSgEKZHkk"
for i in 1 2 3 4; do timeout 100 git push -q -u origin run-1220-squad && { echo pushed; break; }; sleep $((i*5)); done
git log --oneline -1
