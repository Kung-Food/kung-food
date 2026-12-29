import { defineConfig } from '@hey-api/openapi-ts'

export default defineConfig({
  input: 'openapi.json',
  output: {
    // check:api generates into a folder of its own; the -o flag would drop the other output settings.
    path: process.env.API_CLIENT_OUTPUT || 'src/api/generated',
    entryFile: false,
    // One name per line in the import lists, so two API changes do not meet on one long line.
    postProcess: [
      {
        command: 'prettier',
        args: ['--write', '--log-level=warn', '--no-config', '--no-editorconfig', '{{path}}'],
      },
    ],
  },
  plugins: [
    '@hey-api/typescript',
    '@hey-api/sdk',
    { name: '@hey-api/client-fetch', baseUrl: '', throwOnError: true },
  ],
})
