#!/usr/bin/env bash
# checkpoint.sh SEG : save the world, copy the run data into the repo (gzip), commit, push
set -u
SEG=$1; R=/home/user/r1220; RUN=$R/run; RD=$(ls -d $RUN/out/run-* | head -1)
REPO=/home/user/total-mobilization; D=$REPO/levy-mod/docs/agents/runs/2026-12-20-squad-run; mkdir -p $D/world $D/transcripts $D/maps $D/notes $D/logs
n0=$(grep -c "Saving world\|Backing up" $RUN/logs/server.console)
echo save > $RUN/stdin.fifo
for i in $(seq 1 120); do n=$(grep -c "Saving world\|Backing up" $RUN/logs/server.console); [ "$n" -gt "$n0" ] && break; sleep 1; done
sleep 20   # let the .twld finish
cp -f $RUN/world/levy-squad-01.wld $RUN/world/levy-squad-01.twld $D/world/
gzip -c $RD/run.jsonl > $D/run.jsonl.gz; gzip -c $RD/view.jsonl > $D/view.jsonl.gz
rsync -a $RD/notes/ $D/notes/ 2>/dev/null || cp -r $RD/notes/. $D/notes/
[ -d $RD/feedback ] && mkdir -p $D/feedback && cp -r $RD/feedback/. $D/feedback/
ls $RD/maps/*.png | awk 'NR%10==1' | while read f; do cp -n "$f" $D/maps/; done; cp -f "$(ls $RD/maps/*.png | tail -1)" $D/maps/
for h in $RUN/agenthome/levy-agent-*; do id=$(basename $h | sed 's/levy-agent-\(a[0-9]\).*/\1/'); mkdir -p $D/transcripts/$id
  cp -f $h/supervisor.log $D/transcripts/$id/ 2>/dev/null; cp -f $h/*.result.json $D/transcripts/$id/ 2>/dev/null; cp -f $h/routines/*.json $D/transcripts/$id/ 2>/dev/null
  for s in $h/session-*.stream.jsonl; do gzip -c "$s" > $D/transcripts/$id/$(basename $s).gz; done; done
gzip -c $R/tml/tModLoader-Logs/server.log > $D/logs/server.log.gz; gzip -c $RUN/logs/server.console > $D/logs/server.console.gz
cp -f $RUN/perf.jsonl $D/perf.jsonl; cp -f $RUN/agents/*.stderr $D/logs/ 2>/dev/null
python3 -I $R/bin/digest.py $RD $RUN/perf.jsonl > $D/digest-seg$SEG.json
cp -f $R/bin/*.sh $R/bin/*.py $D/ 2>/dev/null; mkdir -p $D/bin; mv $D/*.sh $D/*.py $D/bin/ 2>/dev/null
du -sh $D
cd $REPO && git add -A levy-mod/docs/agents/runs/2026-12-20-squad-run levy-mod/docs/agents/runs/2026-12-20-squad-run.md 2>/dev/null
git commit -qm "Squad run 12-20: segment $SEG data (world, run.jsonl, transcripts, logs, perf)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01QKZziVb146pFyiSgEKZHkk"
for i in 1 2 3 4; do timeout 100 git push -q -u origin run-1220-squad && { echo pushed; break; }; sleep $((i*5)); done
git log --oneline -1
