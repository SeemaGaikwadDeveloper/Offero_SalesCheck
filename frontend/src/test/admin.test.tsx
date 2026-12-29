import { fireEvent, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import type { AdminSaleDetail } from '../api/admin';
import { mockApi, problem } from './mockApi';
import { renderApp } from './renderApp';

const admin = { id: 'u1', email: 'admin@offero.local', displayName: 'Dev Admin', preferredLocale: 'de', roles: ['Admin'] };
const editor = { ...admin, id: 'u2', email: 'editor@offero.local', displayName: 'Dev Editor', roles: ['Editor'] };

const staffApi = (me: unknown) => ({
  '/api/v1/auth/me': () => (me ? me : problem(401)),
  '/api/v1/auth/antiforgery': () => ({ token: 'csrf-1', headerName: 'X-XSRF-TOKEN' }),
  '/api/v1/admin/sales/stats': () => [{ status: 'pendingReview', count: 2 }, { status: 'published', count: 5 }],
  '/api/v1/admin/sales': () => ({ items: [], page: 1, pageSize: 25, total: 0 }),
  '/api/v1/admin/retailers': () => [
    { id: 'r1', name: 'Nordlicht Mode', slug: 'nordlicht-mode', websiteUrl: null, logoUrl: null, description: null, shipsToDe: true,
      status: 'active', isSample: false, storeCount: 1, saleCount: 0, brands: [], updatedAt: '2026-12-27T10:00:00Z' },
  ],
  '/api/v1/admin/stores': () => [],
  '/api/v1/admin/brands': () => [],
  '/api/v1/categories': () => [{ id: 'c1', slug: 'women', name: 'Damen' }],
  '/api/v1/admin/audit-log': () => ({ items: [], page: 1, pageSize: 50, total: 0 }),
  '/api/v1/admin/duplicates/count': () => ({ open: 0 }),
  '/api/v1/admin/import-runs': () => ({ items: [], page: 1, pageSize: 5, total: 0 }),
});

const saleDetail = (overrides: Partial<AdminSaleDetail> = {}): AdminSaleDetail => ({
  id: 's1', retailerId: 'r1', retailerName: 'Nordlicht Mode', title: 'Winterschlussverkauf', description: null, language: 'de',
  translations: [], saleType: 'seasonal', channel: 'inStore', discountMinPct: null, discountMaxPct: 50, discountText: null,
  startsAt: '2026-12-27T09:00:00Z', endsAt: '2027-01-10T22:59:00Z', appliesToAllStores: true, storeIds: [], brandIds: [],
  categoryIds: [], sourceUrl: 'https://example.com/sale', status: 'pendingReview', reviewNote: null, isVisibleNow: false,
  isSample: false, dataSourceId: null, lastCheckedAt: '2026-12-27T09:00:00Z', publishedAt: null,
  createdAt: '2026-12-27T09:00:00Z', updatedAt: '2026-12-27T09:00:00Z', ...overrides,
});

const calls = (fetchMock: ReturnType<typeof mockApi>, path: string, method: string) =>
  fetchMock.mock.calls.filter(([input, init]) =>
    new URL(String(input), 'http://localhost').pathname === path && (init?.method ?? 'GET') === method);

describe('staff area', () => {
  it('sends anonymous visitors to the login page', async () => {
    mockApi(staffApi(null));
    const { location } = renderApp('/admin/sales');

    expect(await screen.findByRole('heading', { name: 'Anmelden' })).toBeInTheDocument();
    expect(location.current?.pathname).toBe('/login');
    expect(location.current?.search).toBe('?returnTo=%2Fadmin%2Fsales');
  });

  it('logs in with the CSRF header and opens the dashboard', async () => {
    const fetchMock = mockApi({ ...staffApi(null), '/api/v1/auth/login': () => admin });
    const { location } = renderApp('/login');

    await userEvent.type(await screen.findByLabelText('E-Mail'), 'admin@offero.local');
    await userEvent.type(screen.getByLabelText('Passwort'), 'Test-Only-Admin-Pw1');
    await userEvent.click(screen.getByRole('button', { name: 'Anmelden' }));

    expect(await screen.findByRole('heading', { name: 'Übersicht' })).toBeInTheDocument();
    expect(location.current?.pathname).toBe('/admin');
    const [, init] = calls(fetchMock, '/api/v1/auth/login', 'POST')[0]!;
    expect((init!.headers as Record<string, string>)['X-XSRF-TOKEN']).toBe('csrf-1');
    expect(JSON.parse(String(init!.body))).toEqual({ email: 'admin@offero.local', password: 'Test-Only-Admin-Pw1' });
    expect(await screen.findByText('Zur Prüfung')).toBeInTheDocument(); // status card
  });

  it('shows a clear message for a wrong password', async () => {
    mockApi({ ...staffApi(null), '/api/v1/auth/login': () => problem(401) });
    renderApp('/login');

    await userEvent.type(await screen.findByLabelText('E-Mail'), 'admin@offero.local');
    await userEvent.type(screen.getByLabelText('Passwort'), 'wrong');
    await userEvent.click(screen.getByRole('button', { name: 'Anmelden' }));

    expect(await screen.findByText('E-Mail oder Passwort ist falsch.')).toBeInTheDocument();
  });

  it('denies signed-in users without a staff role', async () => {
    mockApi(staffApi({ ...admin, roles: [] }));
    renderApp('/admin');

    expect(await screen.findByText('Kein Zugriff')).toBeInTheDocument();
  });

  it('creates a draft with Berlin time converted to UTC', async () => {
    const fetchMock = mockApi({
      ...staffApi(admin),
      '/api/v1/admin/sales': (_url, init) => (init?.method === 'POST' ? saleDetail({ status: 'draft' }) : { items: [], page: 1, pageSize: 25, total: 0 }),
      '/api/v1/admin/sales/s1': () => saleDetail({ status: 'draft' }),
    });
    const { location } = renderApp('/admin/sales/new');

    await waitFor(() => expect(screen.getByRole('option', { name: 'Nordlicht Mode' })).toBeInTheDocument());
    await userEvent.selectOptions(screen.getByLabelText('Händler'), 'r1');
    await userEvent.type(screen.getByLabelText('Titel'), 'Winterschlussverkauf');
    await userEvent.type(screen.getByLabelText('Quelle (Link zum Angebot)'), 'https://example.com/sale');
    await userEvent.type(screen.getByLabelText('Rabatt bis (%)'), '50');
    fireEvent.change(screen.getByLabelText('Beginn'), { target: { value: '2026-12-27T10:00' } });
    fireEvent.change(screen.getByLabelText('Ende'), { target: { value: '2027-01-10T23:59' } });
    await userEvent.click(screen.getByRole('button', { name: 'Als Entwurf speichern' }));

    await waitFor(() => expect(location.current?.pathname).toBe('/admin/sales/s1'));
    const body = JSON.parse(String(calls(fetchMock, '/api/v1/admin/sales', 'POST')[0]![1]!.body));
    expect(body).toMatchObject({
      retailerId: 'r1', title: 'Winterschlussverkauf', sourceUrl: 'https://example.com/sale', discountMaxPct: 50,
      startsAt: '2026-12-27T09:00:00.000Z', endsAt: '2027-01-10T22:59:00.000Z', appliesToAllStores: true, translations: [],
    });
  });

  it('shows server-side field errors', async () => {
    mockApi({
      ...staffApi(admin),
      '/api/v1/admin/sales': (_url, init) =>
        init?.method === 'POST' ? problem(400, { SourceUrl: ['Every sale needs the http(s) link to its source.'] }) : { items: [], page: 1, pageSize: 25, total: 0 },
    });
    renderApp('/admin/sales/new');

    await waitFor(() => expect(screen.getByRole('option', { name: 'Nordlicht Mode' })).toBeInTheDocument());
    await userEvent.click(screen.getByRole('button', { name: 'Als Entwurf speichern' }));

    expect(await screen.findByText('Every sale needs the http(s) link to its source.')).toBeInTheDocument();
    expect(screen.getByText('Bitte die markierten Felder prüfen.')).toBeInTheDocument();
  });

  it('lets only admins approve a sale waiting for review', async () => {
    mockApi({ ...staffApi(editor), '/api/v1/admin/sales/s1': () => saleDetail() });
    renderApp('/admin/sales/s1');
    await screen.findByRole('heading', { level: 1, name: 'Winterschlussverkauf' });
    expect(screen.queryByRole('button', { name: 'Freigeben' })).not.toBeInTheDocument();
  });

  it('approves as admin', async () => {
    const fetchMock = mockApi({
      ...staffApi(admin),
      '/api/v1/admin/sales/s1': () => saleDetail(),
      '/api/v1/admin/sales/s1/approve': () => saleDetail({ status: 'published', isVisibleNow: true }),
    });
    renderApp('/admin/sales/s1');

    await userEvent.click(await screen.findByRole('button', { name: 'Freigeben' }));

    await waitFor(() => expect(calls(fetchMock, '/api/v1/admin/sales/s1/approve', 'POST')).toHaveLength(1));
  });
});
