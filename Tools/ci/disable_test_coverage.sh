#!/usr/bin/env bash
# The pinned GameCI test runner always starts Unity with code coverage and debug
# code generation. This project collects no coverage, yet the instrumentation made
# the same simulation tests about eight times slower than under .NET.
# Run the same tests on optimized code. No test is removed or shortened.
set -euo pipefail
script="${1:?Path to the GameCI run_tests.sh required}"
for flag in '-coverageResultsPath "$FULL_COVERAGE_RESULTS_PATH" \' '-enableCodeCoverage \' '-debugCodeOptimization \' '-coverageOptions "$COVERAGE_OPTIONS" \'; do
  if [[ $(grep -cxF -- "    $flag" "$script") != 1 ]]; then
    echo "::error::GameCI test runner changed; review Tools/ci/disable_test_coverage.sh: $flag"
    exit 1
  fi
done
sed -i -E \
  -e '/^    -(coverageResultsPath|enableCodeCoverage|coverageOptions) .*\\$/d' \
  -e 's/^    -debugCodeOptimization \\$/    -releaseCodeOptimization \\/' "$script"
bash -n "$script"
grep -n -A8 -- '^  unity-editor' "$script"
