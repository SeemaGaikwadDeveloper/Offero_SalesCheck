import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import type { AlertSettings, Favourites } from '../api/account';
import { mockApi, problem } from './mockApi';
import { renderApp } from './renderApp';

const consumer = {
  id: 'u9', email: 'kim@example.com', displayName: 'Kim', preferredLocale: 'de', emailConfirmed: true, roles: [] as string[],
};

const settings = (overrides: Partial<AlertSettings> = {}): AlertSettings => ({
  preferences: {
    emailEnabled: true, notifyNewSales: true, notifyEndingSoon: true, endingSoonHours: 24, frequency: 'instant', digestHour: 8,
    minDiscountPct: null, homePostcode: null, radiusKm: 10, includeOnline: true, categoryIds: [], saleTypes: [], maxEmailsPerDay: 3,
  },
  emailConfirmed: true, consent: 'none', consentSince: null, canReceive: false, ...overrides,
});

const noFavourites: Favourites = { retailers: [], brands: [], stores: [] };

const base = (me: unknown, extra: Record<string, (url: URL, init?: RequestInit) => unknown> = {}) => ({
  '/api/v1/auth/me': () => (me ? me : problem(401)),
  '/api/v1/auth/antiforgery': () => ({ token: 'csrf-1', headerName: 'X-XSRF-TOKEN' }),
  '/api/v1/me/favourites': () => noFavourites,
  '/api/v1/me/alerts': () => settings(),
  '/api/v1/me/consents': () => [],
  '/api/v1/categories': () => [{ id: 'c1', slug: 'women', name: 'Damen' }],
  ...extra,
});

const calls = (fetchMock: ReturnType<typeof mockApi>, path: string, method: string) =>
  fetchMock.mock.calls.filter(([input, init]) =>
    new URL(String(input), 'http://localhost').pathname === path && (init?.method ?? 'GET') === method);

describe('registration and sign-in', () => {
  it('registers and asks to confirm the e-mail address', async () => {
    const fetchMock = mockApi(base(null, { '/api/v1/auth/register': () => ({ status: 'checkInbox' }) }));
    renderApp('/register');

    await userEvent.type(await screen.findByLabelText('E-Mail'), 'kim@example.com');
    await userEvent.type(screen.getByLabelText('Passwort'), 'Sehr-Sicher-2026');
    const submit = screen.getByRole('button', { name: 'Registrieren' });
    expect(submit).toBeDisabled(); // privacy notice not acknowledged yet
    await userEvent.click(screen.getByRole('checkbox', { name: /Datenschutzhinweise/ }));
    await userEvent.click(submit);

    expect(await screen.findByText(/Wir haben dir eine E-Mail an kim@example.com geschickt/)).toBeInTheDocument();
    const [, init] = calls(fetchMock, '/api/v1/auth/register', 'POST')[0]!;
    expect(JSON.parse(String(init!.body))).toEqual({
      email: 'kim@example.com', password: 'Sehr-Sicher-2026', displayName: null, preferredLocale: 'de',
    });
  });

  it('shows password rules from the server next to the field', async () => {
    mockApi(base(null, { '/api/v1/auth/register': () => problem(400, { password: ['Passwords must be at least 12 characters.'] }) }));
    renderApp('/register');

    await userEvent.type(await screen.findByLabelText('E-Mail'), 'kim@example.com');
    await userEvent.type(screen.getByLabelText('Passwort'), 'kurz');
    await userEvent.click(screen.getByRole('checkbox', { name: /Datenschutzhinweise/ }));
    await userEvent.click(screen.getByRole('button', { name: 'Registrieren' }));

    expect(await screen.findByText('Passwords must be at least 12 characters.')).toBeInTheDocument();
  });

  it('confirms the e-mail link and opens the account', async () => {
    const fetchMock = mockApi(base(null, { '/api/v1/auth/confirm-email': () => consumer }));
    const { location } = renderApp('/account/confirm?userId=u9&token=abc');

    await waitFor(() => expect(location.current?.pathname).toBe('/account'));
    expect(await screen.findByRole('heading', { name: 'Dein Konto' })).toBeInTheDocument();
    expect(calls(fetchMock, '/api/v1/auth/confirm-email', 'POST')).toHaveLength(1);
  });

  it('offers a new confirmation link when signing in before confirming', async () => {
    const fetchMock = mockApi(base(null, {
      '/api/v1/auth/login': () => problem(403),
      '/api/v1/auth/resend-confirmation': () => ({ status: 'checkInbox' }),
    }));
    renderApp('/login');

    await userEvent.type(await screen.findByLabelText('E-Mail'), 'kim@example.com');
    await userEvent.type(screen.getByLabelText('Passwort'), 'Sehr-Sicher-2026');
    await userEvent.click(screen.getByRole('button', { name: 'Anmelden' }));
    expect(await screen.findByText(/Bitte bestätige zuerst deine E-Mail-Adresse/)).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: 'Bestätigungslink erneut senden' }));
    expect(await screen.findByText(/ein neuer Link unterwegs/)).toBeInTheDocument();
    expect(calls(fetchMock, '/api/v1/auth/resend-confirmation', 'POST')).toHaveLength(1);
  });

  it('sends consumers to their account after signing in', async () => {
    mockApi(base(null, { '/api/v1/auth/login': () => consumer }));
    const { location } = renderApp('/login');

    await userEvent.type(await screen.findByLabelText('E-Mail'), 'kim@example.com');
    await userEvent.type(screen.getByLabelText('Passwort'), 'Sehr-Sicher-2026');
    await userEvent.click(screen.getByRole('button', { name: 'Anmelden' }));

    await waitFor(() => expect(location.current?.pathname).toBe('/account'));
  });
});

describe('account', () => {
  it('sends anonymous visitors to sign in', async () => {
    mockApi(base(null));
    const { location } = renderApp('/account');
    await waitFor(() => expect(location.current?.pathname).toBe('/login'));
  });

  it('starts the double opt-in for e-mail alerts', async () => {
    const fetchMock = mockApi(base(consumer, {
      '/api/v1/me/consents/email-alerts': () => settings({ consent: 'pending' }),
    }));
    renderApp('/account');

    await userEvent.click(await screen.findByRole('button', { name: 'Benachrichtigungen aktivieren' }));

    await waitFor(() => expect(calls(fetchMock, '/api/v1/me/consents/email-alerts', 'POST')).toHaveLength(1));
    const [, init] = calls(fetchMock, '/api/v1/me/consents/email-alerts', 'POST')[0]!;
    expect(JSON.parse(String(init!.body))).toEqual({ granted: true });
  });

  it('saves alert preferences with postcode and minimum discount', async () => {
    const fetchMock = mockApi(base(consumer, {
      '/api/v1/me/alerts': (_url, init) => (init?.method === 'PUT' ? settings() : settings({ consent: 'active', consentSince: '2026-12-28T10:00:00Z' })),
    }));
    renderApp('/account');

    expect(await screen.findByText('Benachrichtigungen aktiv')).toBeInTheDocument();
    await userEvent.type(screen.getByLabelText('Deine Postleitzahl'), '10178');
    await userEvent.type(screen.getByLabelText('Mindestrabatt in %'), '30');
    await userEvent.click(screen.getByRole('checkbox', { name: 'Damen' }));
    await userEvent.click(screen.getAllByRole('button', { name: 'Speichern' })[0]!);

    await waitFor(() => expect(calls(fetchMock, '/api/v1/me/alerts', 'PUT')).toHaveLength(1));
    const [, init] = calls(fetchMock, '/api/v1/me/alerts', 'PUT')[0]!;
    expect(JSON.parse(String(init!.body))).toMatchObject({ homePostcode: '10178', minDiscountPct: 30, categoryIds: ['c1'] });
  });

  it('lists favourites and removes one', async () => {
    const fetchMock = mockApi(base(consumer, {
      '/api/v1/me/favourites': () => ({ ...noFavourites, retailers: [{ id: 'r1', name: 'Nordlicht Mode', slug: 'nordlicht-mode' }] }),
      '/api/v1/me/favourites/retailers/r1': () => new Response(null, { status: 204 }),
    }));
    renderApp('/account');

    expect(await screen.findByRole('link', { name: 'Nordlicht Mode' })).toHaveAttribute('href', '/retailers/nordlicht-mode');
    await userEvent.click(screen.getByRole('button', { name: 'Nordlicht Mode nicht mehr merken' }));
    await waitFor(() => expect(calls(fetchMock, '/api/v1/me/favourites/retailers/r1', 'DELETE')).toHaveLength(1));
  });

  it('deletes the account only with the password', async () => {
    const fetchMock = mockApi(base(consumer, {
      '/api/v1/me': () => new Response(null, { status: 204 }),
      '/api/v1/auth/logout': () => new Response(null, { status: 204 }),
    }));
    const { location } = renderApp('/account');

    await userEvent.click(await screen.findByRole('button', { name: 'Konto löschen …' }));
    const confirm = screen.getByRole('button', { name: 'Endgültig löschen' });
    expect(confirm).toBeDisabled();
    await userEvent.type(screen.getByLabelText('Zur Bestätigung: dein Passwort'), 'Sehr-Sicher-2026');
    await userEvent.click(confirm);

    await waitFor(() => expect(location.current?.pathname).toBe('/'));
    const [, init] = calls(fetchMock, '/api/v1/me', 'DELETE')[0]!;
    expect(JSON.parse(String(init!.body))).toEqual({ password: 'Sehr-Sicher-2026' });
  });
});

describe('switching accounts', () => {
  it('signs out from the account page and offers the sign-in form again', async () => {
    let signedIn = true;
    const fetchMock = mockApi(base(null, {
      '/api/v1/auth/me': () => (signedIn ? consumer : problem(401)),
      '/api/v1/auth/logout': () => { signedIn = false; return new Response(null, { status: 204 }); },
    }));
    const { location } = renderApp('/account');

    expect(await screen.findByText('Angemeldet als kim@example.com')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Abmelden' })).toBeInTheDocument(); // header
    await userEvent.click(screen.getByRole('button', { name: 'Abmelden / anderes Konto' }));

    await waitFor(() => expect(location.current?.pathname).toBe('/login'));
    expect(calls(fetchMock, '/api/v1/auth/logout', 'POST')).toHaveLength(1);
    expect(await screen.findByRole('link', { name: 'Anmelden' })).toHaveAttribute('href', '/login'); // header for anonymous visitors
  });
});

describe('links from e-mails', () => {
  it('confirms the alerts opt-in', async () => {
    const fetchMock = mockApi(base(null, { '/api/v1/notifications/optin/confirm': () => ({ ok: true }) }));
    renderApp('/alerts/confirm?token=t0k3n');

    expect(await screen.findByRole('heading', { name: 'Benachrichtigungen aktiv' })).toBeInTheDocument();
    const [, init] = calls(fetchMock, '/api/v1/notifications/optin/confirm', 'POST')[0]!;
    expect(JSON.parse(String(init!.body))).toEqual({ token: 't0k3n' });
  });

  it('unsubscribes after one click', async () => {
    const fetchMock = mockApi(base(null, {
      '/api/v1/notifications/unsubscribe': (_url, init) =>
        init?.method === 'POST' ? { ok: true } : { maskedEmail: 'k•••m@example.com', subscribed: true },
    }));
    renderApp('/unsubscribe?token=abc.def');

    expect(await screen.findByText(/an k•••m@example.com senden/)).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Abbestellen' }));

    expect(await screen.findByRole('heading', { name: 'Abgemeldet' })).toBeInTheDocument();
    expect(calls(fetchMock, '/api/v1/notifications/unsubscribe', 'POST')).toHaveLength(1);
  });
});
