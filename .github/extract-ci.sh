#!/bin/bash
# Extract all GitHub configs from ci-master.yml to individual files.
# Run: bash .github/extract-ci.sh
# Or in Git Bash: ./.github/extract-ci.sh

set -e

MASTER=".github/ci-master.yml"
ROOT="$(dirname "$0")/.."

echo "Extracting from $MASTER..."

# Create directories
mkdir -p "$ROOT/.github/workflows"

# Function to extract a section
extract_section() {
    local section="$1"
    local output_file="$2"

    # Use awk to extract content between 'content: |' and next top-level key
    awk -v section="$section" '
        $0 ~ "^" section ":" { in_section=1; next }
        in_section && /^  file: / { next }
        in_section && /^  content: \|/ { in_content=1; next }
        in_content && /^[a-z]/ { in_content=0; in_section=0 }
        in_content { print substr($0, 9) }  # Remove 8-space indent
    ' "$MASTER" > "$ROOT/$output_file"

    if [ -s "$ROOT/$output_file" ]; then
        echo "✓ Created: $output_file"
    else
        echo "✗ Failed: $output_file (empty)"
        rm -f "$ROOT/$output_file"
    fi
}

# Extract each section
extract_section "workflows" "unity-ci" ".github/workflows/unity-ci.yml"
extract_section "dependabot" "" ".github/dependabot.yml"
extract_section "codeowners" "" ".github/CODEOWNERS"

# Fix filenames in the extracted files (the first line might have the filename)
for f in ".github/workflows/unity-ci.yml" ".github/dependabot.yml" ".github/CODEOWNERS"; do
    if [ -f "$ROOT/$f" ]; then
        # Remove first line if it's just a filename
        first_line=$(head -n1 "$ROOT/$f")
        if [[ "$first_line" =~ \.ya?ml$ ]] || [[ "$first_line" == "CODEOWNERS" ]]; then
            tail -n +2 "$ROOT/$f" > "$ROOT/$f.tmp" && mv "$ROOT/$f.tmp" "$ROOT/$f"
        fi
    fi
done

echo ""
echo "Done! Generated files:"
ls -la "$ROOT/.github/workflows/unity-ci.yml" "$ROOT/.github/dependabot.yml" "$ROOT/.github/CODEOWNERS" 2>/dev/null

echo ""
echo "Next steps:"
echo "  git add .github/"
echo "  git commit -m 'ci: add GitHub Actions workflows'"
echo "  git push"