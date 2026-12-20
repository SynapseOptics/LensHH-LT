// The chapters of the LensHH-LT User Guide, in order. Shared by build.js (the
// PDF) and build-help.js (the single-page HTML help, also published on the
// website), so the two always contain the same chapters.
//
// Every docs/*.md page that another page links to must be listed here:
// checkLinks() fails the build otherwise, because a link to a page that is
// not in the bundle is a dead link in both the PDF and the website.
const fs   = require('fs');
const path = require('path');

const order = [
  { file: 'README.md',                    title: 'Overview' },
  { file: 'getting-started.md',           title: 'Getting Started' },
  { file: 'analyses.md',                  title: 'Analyses Reference' },
  { file: 'merit-function.md',            title: 'Merit Function Reference' },
  { file: 'optimization.md',              title: 'Optimization' },
  { file: 'diffractive-surfaces.md',      title: 'Diffractive Surfaces (Binary 2)' },
  { file: 'vignetting-factors.md',        title: 'Automatic Vignetting Factors' },
  { file: 'semi-diameter-variables.md',   title: 'Semi-Diameter as an Optimization Variable' },
  { file: 'gpu-acceleration.md',          title: 'GPU Acceleration' },
  { file: 'polarization.md',              title: 'Polarization Ray Tracing' },
  { file: 'tolerancing.md',               title: 'Tolerancing' },
  { file: 'glass-catalogs.md',            title: 'Glass Catalogs' },
  { file: 'api-cli-mcp.md',               title: 'API, CLI, and MCP' },
  { file: 'agent-stock-lens-workflow.md', title: 'Agent Workflow — Stock-Lens-Based Design' },
  { file: 'sasian-design.md',             title: 'Sasian Design — Stock-Lens Triplet Pipeline' },
  { file: 'building.md',                  title: 'Building from Source' },
];

// Relative markdown links: [text](foo.md) or [text](foo.md#sub). Absolute
// URLs (http:, https:) are not matched.
const MD_LINK = /\]\((?![a-z][a-z0-9+.-]*:)([^)\s#]+?\.md)(#[^)]*)?\)/gi;

// Fail (exit 1) if a chapter is missing from disk, or if any chapter links to
// a .md page that is not itself a chapter.
function checkLinks(docsDir) {
  const listed = new Set(order.map(e => e.file.toLowerCase()));
  const problems = [];
  for (const entry of order) {
    const p = path.join(docsDir, entry.file);
    if (!fs.existsSync(p)) { problems.push(`chapter file not found: ${entry.file}`); continue; }
    const md = fs.readFileSync(p, 'utf-8');
    for (const m of md.matchAll(MD_LINK)) {
      const target = path.basename(m[1]).toLowerCase();
      if (!listed.has(target))
        problems.push(`${entry.file} links to ${m[1]}, which is not a chapter of the guide (add it to docs/build/chapters.js)`);
    }
  }
  if (problems.length) {
    console.error('User Guide link check FAILED:');
    for (const p of problems) console.error('  - ' + p);
    process.exit(1);
  }
}

// Heading anchors, made the way GitHub makes them, because that is what the
// docs' [text](page.md#section) links are written against: lower case, drop
// every character but letters, digits, '_', '-' and spaces, then each space
// becomes '-' (runs are NOT collapsed: "Custom / Filtered" -> "custom--filtered").
// `used` keeps ids unique across the whole bundle ("-2", "-3", ... appended).
function githubSlug(text, used) {
  const plain = text.replace(/<[^>]+>/g, '')
    .replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>')
    .replace(/&quot;/g, '"').replace(/&#39;/g, "'");
  const base = plain.trim().toLowerCase()
    .replace(/[^\p{L}\p{N}_\- ]/gu, '')
    .replace(/ /g, '-') || 'section';
  let slug = base, n = 2;
  while (used.has(slug)) slug = `${base}-${n++}`;
  used.add(slug);
  return slug;
}

// Give every h1-h4 in an HTML fragment that has no id one, from githubSlug.
function addHeadingIds(html, used) {
  return html.replace(/<h([1-4])>([\s\S]*?)<\/h\1>/g,
    (_m, lvl, inner) => `<h${lvl} id="${githubSlug(inner, used)}">${inner}</h${lvl}>`);
}

// Fail (exit 1) if the built page has an in-page link (#id) with no element of
// that id: a [text](page.md#section) link whose section heading was renamed.
function checkAnchors(html, label) {
  const ids = new Set([...html.matchAll(/\sid="([^"]+)"/g)].map(m => m[1]));
  const dead = [...new Set([...html.matchAll(/href="#([^"]+)"/g)].map(m => m[1]))]
    .filter(id => !ids.has(decodeURIComponent(id)));
  if (dead.length) {
    console.error(`${label}: ${dead.length} link(s) to a section that does not exist (fix the link or the heading):`);
    for (const d of dead) console.error('  - #' + d);
    process.exit(1);
  }
}

module.exports = { order, checkLinks, checkAnchors, MD_LINK, githubSlug, addHeadingIds };
