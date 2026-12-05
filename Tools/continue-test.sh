#!/usr/bin/env bash
# CONTINUE through a full quit and relaunch: two Unity processes (FPSKitContinueTest). His real save and wallet are
# backed up in Library/FPSKitTestBackup by session A and put back by session B; if B never gets to, the restore runs here.
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
Tools/unity-batch.sh FPSKitBatch.VerifyContinueA; a=$?
b=1
if [ $a -eq 0 ]; then Tools/unity-batch.sh FPSKitBatch.VerifyContinueB; b=$?; fi
if [ -f Library/FPSKitTestBackup/wallet.txt ]; then Tools/unity-batch.sh FPSKitBatch.RestoreContinueBackup; fi
[ -f Build/ContinueTest/report.txt ] && cat Build/ContinueTest/report.txt
[ $a -eq 0 ] && [ $b -eq 0 ]
