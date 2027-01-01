#!/usr/bin/env bash
set -euo pipefail

for project in \
  'FileProcessor.BusinessLogic.Tests/FileProcessor.BusinessLogic.Tests.csproj' \
  'FileProcessor.FileAggregate.Tests/FileProcessor.FileAggregate.Tests.csproj' \
  'FileProcessor.FileImportLogAggregate.Tests/FileProcessor.FileImportLogAggregate.Tests.csproj' \
  'FileProcessor.FileProfileAggregate.Tests/FileProcessor.FileProfileAggregate.Tests.csproj' \
  'FileProcessor.Tests/FileProcessor.Tests.csproj'; do
  results="$GITHUB_WORKSPACE/TestResults/sonar/$(basename "$project" .csproj)"
  mkdir -p "$results"
  dotnet run --project "$project" --configuration Release --no-build --no-restore --no-launch-profile -- \
    --coverlet --coverlet-output-format opencover --results-directory "$results"
  if ! find "$results" -type f -name '*opencover*.xml' -print -quit | grep -q .; then
    echo "OpenCover report missing for $project" >&2
    exit 1
  fi
done
