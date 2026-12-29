import assert from 'node:assert/strict';
import { registerHooks } from 'node:module';

export async function loadApi(name) {
  const hooks = registerHooks({
    resolve(specifier, context, next) {
      return next(specifier.startsWith('.') && !specifier.endsWith('.ts') ? specifier + '.ts' : specifier, context);
    },
  });
  try {
    return await import(`../../src/api/${name}.ts`);
  } finally {
    hooks.deregister();
  }
}

export function expectRequests(t, expected) {
  const calls = [];
  t.mock.method(globalThis, 'fetch', async (url, options) => {
    if (url === '/api/auth/csrf') return Response.json({ token: 'test-token' });
    const [, , , result, status = 200] = expected[calls.length] ?? [];
    calls.push([options.method, url, options.body && JSON.parse(options.body), options.credentials, options.headers.get('X-CSRF-Token')]);
    return result === undefined ? new Response(null, { status }) : Response.json(result, { status });
  });
  t.after(() => assert.deepEqual(calls, expected.map(([method, path, body]) =>
    [method, '/api/' + path, body, 'same-origin', method === 'GET' ? null : 'test-token'])));
}
