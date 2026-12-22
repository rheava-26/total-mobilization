#!/usr/bin/env bash
# segmented full runs (c1..c3): copy every segment's data into the repo (gzipped), commit and push. ccheckpoint.sh "label"
set -u; LABEL=${1:-checkpoint}
REPO=/home/user/solo-wt; D=$REPO/levy-mod/docs/agents/runs/2026-12-22-solo-ada-3128rc
for r in d1 d2 d3; do R=/home/user/solo3128/$r; [ -d $R ] || continue; mkdir -p $D/$r; cp -f $R/operator.log $D/$r/
  for S in $(ls -d $R/seg* 2>/dev/null); do s=$(basename $S); T=$D/$r/$s; mkdir -p $T/transcripts $T/agent
    RUN=$(ls -d $S/out/run-* 2>/dev/null | head -1); [ -n "$RUN" ] || continue
    for f in run.jsonl view.jsonl; do [ -f $RUN/$f ] && gzip -c $RUN/$f > $T/$f.gz; done
    for d in notes feedback routines; do [ -d $RUN/$d ] && { rm -rf $T/$d; cp -r $RUN/$d $T/$d; }; done
    H=$(ls -d $S/tmp/levy-agent-a1.* 2>/dev/null | head -1)
    if [ -n "$H" ]; then cp -f $H/supervisor.log $H/watcher.log $H/session-*.result.json $T/agent/ 2>/dev/null
      for f in $H/session-*.stream.jsonl; do [ -f "$f" ] && gzip -c "$f" > $T/agent/$(basename $f).gz; done
      P=$HOME/.claude/projects/$(echo "$H" | sed 's|[/.]|-|g'); for f in $P/*.jsonl; do [ -f "$f" ] && gzip -c "$f" > $T/transcripts/$(basename $f).gz; done; fi
    L=$R/tml/tModLoader-Logs/server.log; [ -f $S/server.log ] && L=$S/server.log; [ -f $L ] && [ ! -f $S/kept_ticks -o -f $S/server.log ] && gzip -c $L > $T/server.log.gz
    cp -f $S/saves.log $S/kept_ticks $S/agent.stderr $S/cont_prompt.txt $T/ 2>/dev/null; [ -f $S/health5.log ] && gzip -c $S/health5.log > $T/health5.log.gz
  done; done
cd $REPO && git add $D && git commit -q -m "Solo Ada 3.1.28rc runs (d1-d3): $LABEL

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Claude-Session: https://claude.ai/code/session_01QKZziVb146pFyiSgEKZHkk" && for i in 1 2 3 4; do timeout 100 git push -q && break; sleep $((i*10)); done
du -sh $D
