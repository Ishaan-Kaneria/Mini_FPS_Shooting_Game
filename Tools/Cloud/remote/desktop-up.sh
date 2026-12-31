#!/usr/bin/env bash
# A private desktop on the Studio (display :99) for a sign-in or a look: VNC and noVNC on 127.0.0.1 only, reached from
# the laptop through an SSH tunnel of its own (ssh -o ControlPath=none -N -L 127.0.0.1:6080:127.0.0.1:6080 <host>), never
# exposed. Starts Unity Hub on it (used to add the licence again after a machine-id change: Docs/CLOUD_DEVELOPMENT.md).
D=~/FPSKitCloud/Logs/desktop; mkdir -p "$D"
running() { pgrep -x "$1" >/dev/null; }
running Xvfb || { setsid nohup Xvfb :99 -screen 0 1600x900x24 > "$D/xvfb.log" 2>&1 < /dev/null & sleep 2; }
running fluxbox || { DISPLAY=:99 setsid nohup fluxbox > "$D/fluxbox.log" 2>&1 < /dev/null & }
running x11vnc || { setsid nohup x11vnc -display :99 -localhost -forever -shared -nopw -rfbport 5900 > "$D/x11vnc.log" 2>&1 < /dev/null & sleep 2; }
pgrep -f "websockify --web" >/dev/null || { setsid nohup websockify --web /usr/share/novnc 127.0.0.1:6080 127.0.0.1:5900 > "$D/websockify.log" 2>&1 < /dev/null & }
pgrep -f "/unityhub" >/dev/null || pgrep -x unityhub >/dev/null || { DISPLAY=:99 setsid nohup unityhub --no-sandbox > "$D/hub.log" 2>&1 < /dev/null & }
sleep 8
ss -ltn | grep -E ":(5900|6080) "
ps -eo pid,args | grep -E "Xvfb|x11vnc|websockify|unityhub|fluxbox" | grep -v grep | cut -c1-110
