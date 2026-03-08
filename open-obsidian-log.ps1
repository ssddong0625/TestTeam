$obsidianExe = 'C:\Users\wpeof\AppData\Local\Programs\Obsidian\Obsidian.exe'
if (!(Test-Path $obsidianExe)) {
    throw "Obsidian.exe not found: $obsidianExe"
}
Start-Process $obsidianExe
