#!/usr/bin/env python3
"""
Extract all GitHub configs from ci-master.yml to individual files.
Run: python .github/extract-ci.py
"""
import re
import os
from pathlib import Path

MASTER_FILE = Path(__file__).parent / "ci-master.yml"

def extract_section(content, section_key, sub_key=None):
    """
    Extract a section from the master YAML.
    section_key: e.g. 'workflows', 'dependabot', 'codeowners'
    sub_key: e.g. 'unity-ci' (for workflows)
    """
    lines = content.split('\n')
    in_section = False
    in_subsection = False
    in_content = False
    content_indent = None
    extracted = []
    base_indent = None

    for line in lines:
        # Detect section start
        if line.strip() == f"{section_key}:":
            in_section = True
            continue

        if not in_section:
            continue

        # Detect subsection (for workflows)
        if sub_key and in_section and line.strip() == f"{sub_key}:":
            in_subsection = True
            continue

        if sub_key and in_section and not in_subsection:
            continue

        # Detect file: line (skip)
        if in_content is False and (in_subsection or not sub_key) and line.strip().startswith("file:"):
            continue

        # Detect content: |
        if in_content is False and (in_subsection or not sub_key) and line.strip().startswith("content: |"):
            in_content = True
            # Calculate base indent from this line
            base_indent = len(line) - len(line.lstrip()) + 2  # content is indented 2 more
            continue

        if not in_content:
            continue

        # End of content: line with less indent than content
        if content_indent is None:
            # First content line - determine indent
            content_indent = len(line) - len(line.lstrip())
            if content_indent == 0 and line.strip() == "":
                extracted.append("")
                continue
        else:
            # Check if line has less indent (end of content block)
            line_indent = len(line) - len(line.lstrip())
            if line.strip() and line_indent < content_indent:
                break

        # Remove the content indent
        if line.strip() == "":
            extracted.append("")
        elif content_indent and len(line) >= content_indent:
            extracted.append(line[content_indent:])
        else:
            extracted.append(line)

    return '\n'.join(extracted).rstrip() + '\n'

def main():
    print(f"Reading {MASTER_FILE}...")

    with open(MASTER_FILE, 'r', encoding='utf-8') as f:
        content = f.read()

    sections = {
        '.github/workflows/unity-ci.yml': extract_section(content, 'workflows', 'unity-ci'),
        '.github/dependabot.yml': extract_section(content, 'dependabot'),
        '.github/CODEOWNERS': extract_section(content, 'codeowners'),
    }

    for rel_path, file_content in sections.items():
        if not file_content or file_content.strip() == "":
            print(f"[WARN] Empty content for {rel_path}")
            continue

        full_path = Path(__file__).parent.parent / rel_path
        full_path.parent.mkdir(parents=True, exist_ok=True)

        with open(full_path, 'w', encoding='utf-8') as f:
            f.write(file_content)

        print(f"[OK] Created: {rel_path} ({len(file_content)} chars)")

    print("\nAll files generated successfully!")
    print("Now commit and push:")
    print("  git add .github/")
    print("  git commit -m 'ci: add GitHub Actions workflows'")
    print("  git push")

if __name__ == "__main__":
    main()