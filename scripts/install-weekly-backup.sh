#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
plist="$HOME/Library/LaunchAgents/com.foreversky.backup.plist"
mkdir -p "$HOME/Library/LaunchAgents" "$HOME/Documents/GitHub/foreversky-backups"
cat > "$plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>Label</key><string>com.foreversky.backup</string>
  <key>ProgramArguments</key><array><string>/bin/bash</string><string>$root/scripts/backup-database.sh</string></array>
  <key>EnvironmentVariables</key><dict><key>PATH</key><string>/usr/local/bin:/opt/homebrew/bin:/usr/bin:/bin</string></dict>
  <key>StartCalendarInterval</key><dict><key>Weekday</key><integer>0</integer><key>Hour</key><integer>20</integer><key>Minute</key><integer>0</integer></dict>
  <key>StandardOutPath</key><string>$HOME/Documents/GitHub/foreversky-backups/backup.log</string>
  <key>StandardErrorPath</key><string>$HOME/Documents/GitHub/foreversky-backups/backup.log</string>
</dict>
</plist>
PLIST
launchctl bootout "gui/$(id -u)" "$plist" 2>/dev/null || true
launchctl bootstrap "gui/$(id -u)" "$plist"
echo "Weekly backup is on: every Sunday at 8 PM (or the next time the Mac is awake). Files go to ~/Documents/GitHub/foreversky-backups."
