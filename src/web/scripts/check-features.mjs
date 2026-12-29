import { readFileSync, readdirSync, writeFileSync } from 'node:fs'
import { dirname, join, posix, relative, sep } from 'node:path'

const root = join(import.meta.dirname, '../src')
const baselinePath = join(import.meta.dirname, 'feature-imports.json')
const specifier = /(?:\bfrom\s*|\bimport\s*\(?\s*)(['"])((?:@\/|\.\.?\/)[^'"\n]+)\1/g

/** Names the feature a path under src/ belongs to, "shared" for shared/, or null for any other folder. */
function findOwner(path) {
  const [top, name] = path.split('/')
  if (top === 'shared') return 'shared'
  return top === 'features' ? name : null
}

/** Lists the source files of the features and of shared/, without tests: a journey may render any page. */
function listFiles() {
  return ['features', 'shared']
    .flatMap((folder) => readdirSync(join(root, folder), { recursive: true, withFileTypes: true }))
    .filter((entry) => entry.isFile() && /\.(ts|vue)$/.test(entry.name) && !entry.name.endsWith('.test.ts'))
    .map((entry) => relative(root, join(entry.parentPath, entry.name)).split(sep).join('/'))
    .sort()
}

/** Finds which feature imports which, as "from -> to" with the files that do it. Any feature may import shared/. */
function findEdges() {
  const edges = new Map()
  for (const file of listFiles()) {
    const from = findOwner(file)
    for (const [, , path] of readFileSync(join(root, file), 'utf8').matchAll(specifier)) {
      const to = findOwner(path.startsWith('@/') ? path.slice(2) : posix.join(dirname(file), path))
      if (!to || to === from || to === 'shared') continue
      const edge = `${from} -> ${to}`
      edges.set(edge, (edges.get(edge) ?? new Set()).add(file))
    }
  }
  return edges
}

const edges = findEdges()
if (process.argv.includes('--update')) {
  writeFileSync(baselinePath, `${JSON.stringify([...edges.keys()].sort(), null, 2)}\n`)
  console.log(`ok   wrote ${edges.size} feature imports to scripts/feature-imports.json`)
  process.exit(0)
}

const baseline = JSON.parse(readFileSync(baselinePath, 'utf8'))
const added = [...edges.keys()].filter((edge) => !baseline.includes(edge)).sort()
const gone = baseline.filter((edge) => !edges.has(edge))

if (gone.length > 0) console.log(`note ${gone.join(', ')} is gone. Run \`npm run check:features -- --update\` so it cannot come back.`)
if (added.length > 0) {
  for (const edge of added) console.error(`FAIL new feature import ${edge}: ${[...edges.get(edge)].join(', ')}`)
  console.error('Move what both features need to src/shared/, which any feature may import.')
  console.error('If the new import is right, run `npm run check:features -- --update` and commit the result.')
  process.exit(1)
}
console.log(`ok   ${edges.size} feature imports, none new`)
