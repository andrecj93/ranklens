#!/usr/bin/env bash
# From the project root run bash verify.sh /path/to/ten_point_lower_bound.tsv.gz /path/to/appendix.txt
set -euo pipefail
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
archive="${1:?Pass the compressed Waterloo archive as the first argument}"
appendix="${2:?Pass the text extracted from Hayat et al. as the second argument}"
out="$(mktemp -d)"
trap 'rm -rf -- "$out"' EXIT
for project in Waterloo Sweep Waves Explorer Crosscheck Grid Dynamics Search Plasma; do
  dotnet build "$project" -c Release -m:1 --disable-build-servers
done
function ranklens_run() {
  local project=$1
  shift
  dotnet run --project "$project" --no-build -c Release -- "$@"
}
function ranklens_expect_rejection() {
  if ranklens_run "$@" >"$out/log.txt" 2>&1; then
    echo "Unexpected acceptance of invalid data"
    exit 1
  fi
}
ranklens_run Waterloo "$archive" --test > "$out/example.json"
cmp Waterloo/example.json "$out/example.json"
ranklens_run Sweep "$archive" Sweep/signs.tsv "$out/priority.csv" > "$out/report.json"
cmp Sweep/priority.csv "$out/priority.csv"
cmp Sweep/report.json "$out/report.json"
ranklens_run Waves demo
ranklens_run Waves audit "$appendix" Waves/witnesses.tsv "$out/observed"
diff -r Waves/reference "$out/observed"
ranklens_run Grid test
ranklens_run Grid catalog "$appendix"
ranklens_run Plasma audit Plasma > "$out/plasma.json"
ranklens_run Plasma export Plasma "$out/plasma.html"
ranklens_run Plasma predict 1 -4 1 2 101 100 .01 100 > "$out/off-resonance.json"
grep -q '"exact": false' "$out/off-resonance.json"
grep -q '"reviewField": true' "$out/plasma.json"
ranklens_expect_rejection Plasma predict 1 -4 1 2 1 0 .01 100
ranklens_expect_rejection Plasma predict 1 -4 2 -8 1 1 .01 100
ranklens_expect_rejection Plasma predict 1 -4 1 2 1 1 NaN 100
ranklens_expect_rejection Plasma predict 1 -4 1 2 1 1 .01 -5
mkdir -p "$out/corrupt/reference"
sed '0,/"epsilon": 0.01/s//"epsilon": 0.02/' Plasma/reference/field.json > "$out/corrupt/reference/field.json"
cp Plasma/{holdout,dealiased,stress}.json "$out/corrupt/"
cp Plasma/reference/stress-frames.json "$out/corrupt/reference/"
ranklens_expect_rejection Plasma audit "$out/corrupt"
ranklens_run Dynamics --test > "$out/dynamics.json"
ranklens_run Dynamics --radius-test > "$out/radius.json"
cmp Dynamics/radius.json "$out/radius.json"
ranklens_run Dynamics 3330 4625 -2 419 > "$out/direction.json"
ranklens_run Search test
ranklens_run Search "$out/observed/directions.csv" "$out/search"
diff -r Search/results "$out/search"
if [ "${3:-}" != "" ]; then
  ranklens_run Crosscheck "$archive" "$3" Sweep/signs.tsv --test > "$out/crosscheck.json"
  if grep -q '"referenceSnapshot": true' "$out/crosscheck.json"; then
    cmp Crosscheck/report.json "$out/crosscheck.json"
  else
    echo "Different ICARM version. Inspect the new results."
    cat "$out/crosscheck.json"
  fi
fi
ranklens_run Explorer Sweep/signs.tsv "$out/report.json" "$out/observed/regression.csv" "$out/result.html"
head -n 100 Sweep/signs.tsv > "$out/short.tsv"
ranklens_expect_rejection Sweep "$archive" "$out/short.tsv" "$out/missing.csv"
ranklens_expect_rejection Explorer "$out/short.tsv" "$out/report.json" "$out/observed/regression.csv" "$out/bad.html"
head -n 54 Waves/witnesses.tsv > "$out/missing.tsv"
ranklens_expect_rejection Waves audit "$appendix" "$out/missing.tsv" "$out/incomplete"
ranklens_expect_rejection Waterloo "$out/short.tsv"
ranklens_expect_rejection Dynamics 2 -49 190 156
ranklens_expect_rejection Grid list 0 2 16
ranklens_expect_rejection Search "$out/short.tsv" "$out/reject"
echo "Reference outputs matched. Negative controls rejected."
