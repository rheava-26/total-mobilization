#!/usr/bin/env bash
# copy each run's data into the repo (gzipped), commit and push. checkpoint.sh "label" [runs...]
set -u; LABEL=${1:-checkpoint}; shift; RUNS=${*:-r1 r2 r3}
REPO=/home/user/total-mobilization; D=$REPO/levy-mod/docs/agents/runs/2026-12-20-solo-ada
for r in $RUNS; do S=/home/user/solo/$r; [ -d $S ] || continue; T=$D/$r; mkdir -p $T/transcripts $T/agent
  RUN=$(ls -d $S/out/run-* | head -1)
  for f in run.jsonl view.jsonl; do [ -f $RUN/$f ] && gzip -c $RUN/$f > $T/$f.gz; done
  for d in notes feedback routines; do [ -d $RUN/$d ] && { rm -rf $T/$d; cp -r $RUN/$d $T/$d; }; done
  H=$(ls -d $S/tmp/levy-agent-a1.* 2>/dev/null | head -1)
  if [ -n "$H" ]; then cp -f $H/supervisor.log $H/watcher.log $H/session-*.result.json $T/agent/ 2>/dev/null
    for f in $H/session-*.stream.jsonl; do [ -f "$f" ] && gzip -c "$f" > $T/agent/$(basename $f).gz; done
    P=$HOME/.claude/projects/$(echo "$H" | sed 's|[/.]|-|g'); for f in $P/*.jsonl; do [ -f "$f" ] && gzip -c "$f" > $T/transcripts/$(basename $f).gz; done; fi
  [ -f $S/tml/tModLoader-Logs/server.log ] && gzip -c $S/tml/tModLoader-Logs/server.log > $T/server.log.gz
  cp -f $S/operator.log $S/health.log $S/agent.stderr $T/ 2>/dev/null; [ -f $S/health5.log ] && gzip -c $S/health5.log > $T/health5.log.gz
done
cd $REPO && git add $D && git commit -q -m "Solo Ada runs: $LABEL

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01QKZziVb146pFyiSgEKZHkk" && for i in 1 2 3 4; do timeout 100 git push -q && break; sleep $((i*10)); done
du -sh $D
