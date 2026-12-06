const [base, email, password] = process.argv.slice(2);
if (!base || !email || !password) throw new Error('Missing isolated smoke test arguments');

async function post(path, body, token) {
  return fetch(`${base}${path}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: body === null ? undefined : JSON.stringify(body),
  });
}

const register = await post('/api/users',
  { firstName: 'Phase', middleName: null, lastName: 'Tester', email, password });
const login = await post('/api/auth/login', { email, password });
if (!login.ok) throw new Error(`Login failed: ${login.status}, registration: ${register.status}`);
const { accessToken } = await login.json();
async function get() {
  return fetch(`${base}/api/users/me/career-preferences`,
    { headers: { Authorization: `Bearer ${accessToken}` } });
}
const pending = await get();
const pendingData = await pending.json();
const skip = await post('/api/users/me/onboarding/skip', null, accessToken);
const skipped = await skip.json();
const repeat = await post('/api/users/me/onboarding/skip', null, accessToken);
const conflict = await post('/api/users/me/onboarding/complete', {}, accessToken);
const after = await get();
const afterData = await after.json();
const unauthenticated = await fetch(`${base}/api/users/me/career-preferences`);
console.log(JSON.stringify({
  registration: register.status, login: login.status,
  pending: pending.status, pendingStatus: pendingData.status,
  skip: skip.status, skippedStatus: skipped.status,
  repeatedSkip: repeat.status, conflictingComplete: conflict.status,
  afterStatus: afterData.status, unauthenticated: unauthenticated.status,
}));
