// Signs a local token with "dotnet user-jwts" (DEC-003) and keeps it in .env.local (gitignored), where only "npm run dev" reads it.
// npm run token -- <subject> <allowed email> [display name]
import { execFileSync } from 'node:child_process';
import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const [subject, email, name] = process.argv.slice(2);
if (!subject || !email) {
  console.error('Usage: npm run token -- <subject> <allowed email> [display name]');
  process.exit(2);
}

const api = fileURLToPath(new URL('../../Takamura.API', import.meta.url));
const claims = ['--claim', `email=${email}`, ...(name ? ['--claim', `name=${name}`] : [])];
const token = execFileSync('dotnet', ['user-jwts', 'create', '--project', api, '--name', subject, '--scope', 'access_as_user', ...claims, '--output', 'token'], { encoding: 'utf8' }).trim();

const file = fileURLToPath(new URL('../.env.local', import.meta.url));
let kept = [];
try {
  kept = readFileSync(file, 'utf8').split('\n').filter((line) => line && !line.startsWith('VITE_DEV_TOKEN='));
} catch (error) {
  if (error.code !== 'ENOENT') throw error;
}
writeFileSync(file, `${[...kept, `VITE_DEV_TOKEN=${token}`].join('\n')}\n`, { mode: 0o600 });
console.log('Token saved in .env.local. Restart "npm run dev" to use it.');
