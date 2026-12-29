import { spawn, type ChildProcessWithoutNullStreams } from 'node:child_process';
import { createInterface } from 'node:readline';
import { fileURLToPath } from 'node:url';
import { chromium, expect, test as base, type Page } from '@playwright/test';

type Host = { origin: string; password: string; spki: string; upload: string };

export const test = base.extend<{ host: Host }>({
  host: async ({}, use) => {
    const assembly =
      process.env.WARDROBE_TEST_FIXTURE_DLL ??
      fileURLToPath(
        new URL(
          '../../Wardrobe.Fixtures/bin/Release/net10.0/Wardrobe.Fixtures.dll',
          import.meta.url,
        ),
      );
    const child = spawn('dotnet', [assembly, 'serve'], {
      stdio: 'pipe',
      windowsHide: true,
    });
    child.stderr.resume();
    child.stdin.on('error', () => {});
    const stopped = new Promise<{ code: number | null; error?: Error }>((resolve) => {
      child.once('exit', (code) => resolve({ code }));
      child.once('error', (error) => resolve({ code: null, error }));
    });

    try {
      await use(await readHost(child, stopped));
    } finally {
      // EOF lets the fixture stop its own API child and remove its owned temp directory.
      child.stdin.end();
      const result = await withTimeout(stopped, 40_000, 'The fixture did not shut down.');
      if (result.error || result.code !== 0)
        throw new Error(
          'The fixture exited unexpectedly. Check the owner-built inputs and local runtime.',
        );
    }
  },

  page: async ({ host, viewport }, use) => {
    const browser = await chromium.launch({
      args: ['--ignore-certificate-errors-spki-list=' + host.spki],
    });
    try {
      const context = await browser.newContext({
        viewport,
        serviceWorkers: 'block',
      });
      const fixtureOrigin = new URL(host.origin).origin;
      await context.route('**/*', (route) =>
        new URL(route.request().url()).origin === fixtureOrigin ? route.continue() : route.abort(),
      );
      await use(await context.newPage());
    } finally {
      await browser.close();
    }
  },
});

async function readHost(
  child: ChildProcessWithoutNullStreams,
  stopped: Promise<{ code: number | null; error?: Error }>,
): Promise<Host> {
  const reader = createInterface({ input: child.stdout });
  try {
    const line = await withTimeout(
      Promise.race([
        new Promise<string>((resolve) => reader.once('line', resolve)),
        stopped.then(() => {
          throw new Error('The fixture stopped before starting. Check the owner-built inputs.');
        }),
      ]),
      40_000,
      'The fixture API did not start in time.',
    );
    const host = JSON.parse(line) as Host;
    const origin = new URL(host.origin);
    if (
      origin.protocol !== 'https:' ||
      origin.hostname !== '127.0.0.1' ||
      !origin.port ||
      origin.pathname !== '/' ||
      origin.username ||
      origin.password ||
      origin.search ||
      origin.hash ||
      !/^[A-Za-z0-9+/]{43}=$/.test(host.spki) ||
      typeof host.password !== 'string' ||
      typeof host.upload !== 'string'
    ) {
      throw new Error('The fixture startup data was invalid.');
    }
    return host;
  } finally {
    reader.close();
    child.stdout.resume();
  }
}

async function withTimeout<T>(work: Promise<T>, ms: number, message: string): Promise<T> {
  let timer: ReturnType<typeof setTimeout> | undefined;
  try {
    return await Promise.race([
      work,
      new Promise<never>((_resolve, reject) => {
        timer = setTimeout(() => reject(new Error(message)), ms);
      }),
    ]);
  } finally {
    clearTimeout(timer);
  }
}

export async function signIn(page: Page, host: Host, path: string): Promise<void> {
  await page.goto(new URL(path, host.origin).href);
  const field = page.getByLabel('Owner password');
  await expect(field).toBeVisible();
  await field.fill(host.password);
  await field.press('Enter');
  await expect(page).toHaveURL(new URL(path, host.origin).href);
}

export { expect } from '@playwright/test';
