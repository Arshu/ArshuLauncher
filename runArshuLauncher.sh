#!/bin/sh
# Runs csharp/Tools/ArshuLauncher/runArshuLauncher.cs from this folder (the workspace), passing its options through
cd "$(dirname "$0")" || exit 1
exec dotnet run csharp/Tools/ArshuLauncher/runArshuLauncher.cs -- "$@"
