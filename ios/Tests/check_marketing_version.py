from pathlib import Path
import re
import sys


root = Path(__file__).resolve().parents[2]
patterns = {
    ".github/workflows/build.yml": r"^\s*EUSHULLY_RELEASE_VERSION:\s*['\"](\d+\.\d+\.\d+)['\"]\s*$",
    "ios/build-app.sh": r'\bMARKETING_VERSION="\$\{IOS_MARKETING_VERSION:-(\d+\.\d+\.\d+)\}"',
    "ios/project.yml": r"^\s*MARKETING_VERSION:\s*['\"](\d+\.\d+\.\d+)['\"]\s*$",
    "project/app/build.gradle": r'versionName\s*\([^\n]*"([0-9]+\.[0-9]+\.[0-9]+)-"',
    "native/switch/CMakeLists.txt": r'^\s*set\(EUSHULLY_SWITCH_VERSION\s+"(\d+\.\d+\.\d+)"\)\s*$',
}
versions = {}
for path, pattern in patterns.items():
    matches = re.findall(pattern, (root / path).read_text(encoding="utf-8"), re.MULTILINE)
    if len(matches) != 1:
        sys.exit(f"{path}: expected one base marketing version, found {len(matches)}")
    versions[path] = matches[0]
if len(set(versions.values())) != 1:
    sys.exit("Base marketing versions differ:\n" + "\n".join(f"{path}: {v}" for path, v in versions.items()))
print(f"Base marketing version matches: {next(iter(versions.values()))}")
