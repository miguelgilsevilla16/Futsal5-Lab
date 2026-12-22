#!/bin/sh
# Genera docs/MANUAL.pdf (una página A4) a partir de docs/MANUAL.md. Requiere pandoc y wkhtmltopdf.
set -e
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
pandoc docs/MANUAL.md -s --metadata title="Guía rápida" -c docs/manual.css -o "$tmp/m.html" --embed-resources
python3 -c "import re,sys;p=sys.argv[1];s=open(p).read();open(p,'w').write(re.sub(r'<header id=\"title-block-header\">.*?</header>','',s,flags=re.S))" "$tmp/m.html"
wkhtmltopdf -q --disable-smart-shrinking -s A4 -T 14mm -B 12mm -L 15mm -R 15mm "$tmp/m.html" docs/MANUAL.pdf
pdfinfo docs/MANUAL.pdf | grep Pages
rm -rf "$tmp"
