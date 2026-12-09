#!/usr/bin/env bash
# export_build.sh COMMIT DIR : a copy of levy-mod at an older COMMIT (e.g. 9a66d03 = Levy 3.1.25 plus the movement lab) with this checkout's real-move lab laid over it,
# so the benchmark replays the same cases on that build: DIR/levy-mod/tools/agents/agentlink_lab.sh -b then builds and runs it (its own REPO is DIR).
# Laid over: AgentRealMoveLab.cs (new), its one registration line in AgentLinkLab.cs, and the lab client, lab script and cases from this checkout.
set -eu
C=${1:?commit}; D=${2:?dir}
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; SRC="$(cd "$HERE/../../.." && pwd)"   # this checkout's levy-mod
REPO="$(cd "$SRC/.." && pwd)"
rm -rf "$D"; mkdir -p "$D"
git -C "$REPO" archive "$C" levy-mod | tar -x -C "$D"
L=$D/levy-mod/Levy/Common/Agents/Link
cp "$SRC/Levy/Common/Agents/Link/AgentRealMoveLab.cs" "$L/"
grep -q 'AgentRealMoveLab.Register()' "$L/AgentLinkLab.cs" || sed -i 's/AgentMoveLab.Register();/AgentMoveLab.Register(); AgentRealMoveLab.Register();/' "$L/AgentLinkLab.cs"
grep -q 'AgentRealMoveLab.Register()' "$L/AgentLinkLab.cs" || { echo "could not register AgentRealMoveLab in $L/AgentLinkLab.cs"; exit 1; }
cp "$SRC/tools/agents/agentlink_test.py" "$SRC/tools/agents/agentlink_lab.sh" "$D/levy-mod/tools/agents/"
rm -rf "$D/levy-mod/tools/agents/realmoves"; cp -r "$SRC/tools/agents/realmoves" "$D/levy-mod/tools/agents/"
echo "exported $C to $D with the real-move lab"
