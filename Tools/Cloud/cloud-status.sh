#!/usr/bin/env bash
# One short look at the Studio: reachable, resources, the Unity lock, the newest jobs, and which persistence markers survived.
#   Tools/Cloud/cloud-status.sh [n]      (n = how many recent jobs, default 5)
. "$(dirname "${BASH_SOURCE[0]}")/common.sh"
cloud "R=$REMOTE_ROOT
echo \"studio: up \$(awk '{printf \"%d min\", \$1/60}' /proc/uptime), boot \$(cut -c1-8 /proc/sys/kernel/random/boot_id), \$(nproc) cpus\"
[ -x \$R/bin/fpskit-job.sh ] || { echo 'runner not installed: run Tools/Cloud/cloud-sync.sh'; exit 0; }
bash \$R/bin/fpskit-job.sh preflight | sed 's/^/preflight: /'
echo \"library: \$(du -sh \$R/Project/Library 2>/dev/null | cut -f1 || echo none), builds \$(du -sh \$R/Builds 2>/dev/null | cut -f1)\"
b=\$(cat /proc/sys/kernel/random/boot_id)
for f in \$R/.persist_marker /home/zeus/.fpskit_persist_marker /usr/local/share/.fpskit_persist_marker /tmp/.fpskit_persist_marker; do
  if [ -f \$f ]; then [ \"\$(cut -d' ' -f2 \$f)\" = \"\$b\" ] && s='this boot' || s='SURVIVED a restart'; else s='gone'; fi; echo \"persist: \$f: \$s\"; done
command -v rsync >/dev/null || echo 'rsync: MISSING (cloud-sync installs it again)'
echo jobs:; bash \$R/bin/fpskit-job.sh list ${1:-5} | sed 's/^/  /'"
