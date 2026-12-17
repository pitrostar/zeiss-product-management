"""Run dotnet with local SQL settings resolved by Compose, never by a shell."""

import json
import os
import subprocess
import sys

if len(sys.argv) < 2:
    sys.exit("Usage: python3 scripts/local-db.py <dotnet arguments>")

# Capture only in memory. Resolved Compose configuration contains credentials.
config = subprocess.run(
    ["docker", "compose", "config", "--format", "json"],
    capture_output=True,
)
if config.returncode:
    sys.exit("Cannot resolve Compose settings. Check Docker Compose and .env.")

server = json.loads(config.stdout)["services"]["sqlserver"]
# Compose doubles dollar signs in serialized configuration for re-interpolation.
os.environ["LocalSql__Password"] = server["environment"]["MSSQL_SA_PASSWORD"].replace("$$", "$")
os.environ["LocalSql__Port"] = str(server["ports"][0]["published"])
os.execvp("dotnet", ["dotnet", *sys.argv[1:]])
