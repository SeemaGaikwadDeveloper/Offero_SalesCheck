import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import type { DataSourceDetail, DataSourceListItem, DuplicateCandidate, ImportRunDetail } from '../api/imports';
import { parseConfiguration } from '../features/admin/DataSourceEditorPage';
import { mockApi, problem } from './mockApi';
import { renderApp } from './renderApp';

const admin = { id: 'u1', email: 'admin@offero.local', displayName: 'Dev Admin', preferredLocale: 'de', roles: ['Admin'] };
const editor = { ...admin, id: 'u2', roles: ['Editor'] };

const source: DataSourceListItem = {
  id: 'ds1', name: 'Nordlicht Feed', connectorType: 'affiliate-feed', retailerId: 'r1', retailerName: 'Nordlicht Mode',
  isEnabled: true, autoPublish: false, scheduleCron: '0 */6 * * *', isSample: true, termsReviewedAt: '2026-12-27T09:00:00Z',
  lastRunAt: null, lastSuccessAt: null, lastRunStatus: null,
};

const detail: DataSourceDetail = {
  ...source, configuration: { filePath: 'nordlicht-sample.csv', landingUrl: 'https://example.com/sale' }, expireWhenMissing: true,
  termsReviewedByEmail: 'admin@offero.local', termsNotes: 'Sample', complianceOk: true,
  createdAt: '2026-12-27T09:00:00Z', updatedAt: '2026-12-27T09:00:00Z',
};

const runDetail: ImportRunDetail = {
  run: {
    id: 'run1', dataSourceId: 'ds1', dataSourceName: 'Nordlicht Feed', trigger: 'manual', status: 'succeeded',
    startedAt: '2026-12-28T10:00:00Z', finishedAt: '2026-12-28T10:00:02Z', itemsSeen: 1, itemsCreated: 1, itemsUpdated: 0,
    itemsUnchanged: 0, itemsDuplicate: 0, itemsSkipped: 0, itemsFailed: 0, salesExpired: 0, message: null,
  },
  items: [{
    id: 1, externalRef: 'campaign', sourceUrl: 'https://example.com/sale', outcome: 'created', saleId: 's9',
    saleTitle: 'Winterschlussverkauf online', fetchedAt: '2026-12-28T10:00:01Z', payload: { discountedProducts: 8 },
  }],
  errors: [],
};

const pair: DuplicateCandidate = {
  id: 'd1', score: 0.82, reason: 'similar', status: 'open', createdAt: '2026-12-28T10:00:00Z', resolvedAt: null,
  sale: {
    id: 's9', title: 'Winterschlussverkauf online', retailerId: 'r1', retailerName: 'Nordlicht Mode', status: 'pendingReview',
    startsAt: '2026-12-28T10:00:00Z', endsAt: null, discountMinPct: 29, discountMaxPct: 50, sourceUrl: 'https://example.com/a',
    dataSourceName: 'Nordlicht Feed', isSample: true,
  },
  existing: {
    id: 's1', title: 'Winterschlussverkauf: bis zu 50 %', retailerId: 'r1', retailerName: 'Nordlicht Mode', status: 'published',
    startsAt: '2026-12-26T10:00:00Z', endsAt: '2027-01-10T22:59:00Z', discountMinPct: null, discountMaxPct: 50,
    sourceUrl: 'https://example.com/b', dataSourceName: null, isSample: true,
  },
};

const api = (me: unknown, extra: Record<string, (url: URL, init?: RequestInit) => unknown> = {}) => ({
  '/api/v1/auth/me': () => me,
  '/api/v1/auth/antiforgery': () => ({ token: 'csrf-1', headerName: 'X-XSRF-TOKEN' }),
  '/api/v1/admin/data-sources': () => [source],
  '/api/v1/admin/data-sources/ds1': () => detail,
  '/api/v1/admin/import-runs': () => ({ items: [runDetail.run], page: 1, pageSize: 10, total: 1 }),
  '/api/v1/admin/import-runs/run1': () => runDetail,
  '/api/v1/admin/retailers': () => [
    { id: 'r1', name: 'Nordlicht Mode', slug: 'nordlicht-mode', websiteUrl: null, logoUrl: null, description: null, shipsToDe: true,
      status: 'active', isSample: true, storeCount: 1, saleCount: 0, brands: [], updatedAt: '2026-12-27T10:00:00Z' },
  ],
  '/api/v1/admin/connectors': () => [{
    type: 'affiliate-feed', displayName: 'Affiliate product feed (CSV)', capabilities: ['usesHttp', 'requiresTermsReview'],
    configurationSchema: {}, exampleConfiguration: { filePath: 'example.csv', landingUrl: 'https://example.com/sale' },
  }],
  '/api/v1/admin/duplicates': () => ({ items: [pair], page: 1, pageSize: 20, total: 1 }),
  ...extra,
});

const calls = (fetchMock: ReturnType<typeof mockApi>, path: string, method: string) =>
  fetchMock.mock.calls.filter(([input, init]) =>
    new URL(String(input), 'http://localhost').pathname === path && (init?.method ?? 'GET') === method);

describe('data sources', () => {
  it('lists sources and opens the run after "import now"', async () => {
    const fetchMock = mockApi(api(admin, { '/api/v1/admin/data-sources/ds1/run': () => ({ jobId: null, runId: 'run1' }) }));
    const { location } = renderApp('/admin/data-sources');

    const [sourceLink] = await screen.findAllByRole('link', { name: 'Nordlicht Feed' }); // list entry, then recent run
    expect(sourceLink).toHaveAttribute('href', '/admin/data-sources/ds1');
    expect(screen.getByText(/Zeitplan: 0 \*\/6 \* \* \*/)).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Jetzt importieren' }));

    await waitFor(() => expect(location.current?.pathname).toBe('/admin/import-runs/run1'));
    expect(calls(fetchMock, '/api/v1/admin/data-sources/ds1/run', 'POST')).toHaveLength(1);
    expect(await screen.findByRole('heading', { name: 'Importlauf' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Winterschlussverkauf online' })).toHaveAttribute('href', '/admin/sales/s9');
  });

  it('hides changes from editors', async () => {
    mockApi(api(editor));
    renderApp('/admin/data-sources');

    expect((await screen.findAllByRole('link', { name: 'Nordlicht Feed' })).length).toBeGreaterThan(0);
    expect(screen.queryByRole('button', { name: 'Jetzt importieren' })).not.toBeInTheDocument();
    expect(screen.queryByRole('link', { name: /Neue Datenquelle/ })).not.toBeInTheDocument();
  });

  it('rejects invalid JSON before sending and shows server field errors', async () => {
    const fetchMock = mockApi(api(admin, {
      '/api/v1/admin/data-sources/ds1': (_url, init) =>
        init?.method === 'PUT' ? problem(400, { configuration: ['filePath must be a relative path.'] }) : detail,
    }));
    renderApp('/admin/data-sources/ds1');

    const config = await screen.findByLabelText('Konfiguration (JSON)');
    await userEvent.clear(config);
    await userEvent.type(config, 'not json');
    await userEvent.click(screen.getByRole('button', { name: 'Speichern' }));
    expect(await screen.findByText('Die Konfiguration muss ein gültiges JSON-Objekt sein.')).toBeInTheDocument();
    expect(calls(fetchMock, '/api/v1/admin/data-sources/ds1', 'PUT')).toHaveLength(0);

    await userEvent.clear(config);
    await userEvent.click(config);
    await userEvent.paste('{"filePath":"../x.csv","landingUrl":"https://example.com"}');
    await userEvent.click(screen.getByRole('button', { name: 'Speichern' }));
    expect(await screen.findByText('filePath must be a relative path.')).toBeInTheDocument();
    const [, init] = calls(fetchMock, '/api/v1/admin/data-sources/ds1', 'PUT')[0]!;
    expect(JSON.parse(String(init!.body))).toMatchObject({
      name: 'Nordlicht Feed', connectorType: 'affiliate-feed', configuration: { filePath: '../x.csv' }, termsReviewed: true,
    });
  });

  it('parses only JSON objects as configuration', () => {
    expect(parseConfiguration('{"a":1}')).toEqual({ a: 1 });
    expect(parseConfiguration('[1]')).toBeNull();
    expect(parseConfiguration('null')).toBeNull();
    expect(parseConfiguration('{')).toBeNull();
  });
});

describe('duplicates', () => {
  it('keeps the chosen sale and removes the other', async () => {
    const fetchMock = mockApi(api(admin, { '/api/v1/admin/duplicates/d1/merge': () => ({ ...pair, status: 'merged' }) }));
    renderApp('/admin/duplicates');

    const existing = await screen.findByRole('region', { name: 'Vorhandener Sale' });
    expect(screen.getByText('82 % ähnlich')).toBeInTheDocument();
    await userEvent.click(within(existing).getByRole('button', { name: 'Diesen behalten, anderen entfernen' }));

    await waitFor(() => expect(calls(fetchMock, '/api/v1/admin/duplicates/d1/merge', 'POST')).toHaveLength(1));
    const [, init] = calls(fetchMock, '/api/v1/admin/duplicates/d1/merge', 'POST')[0]!;
    expect(JSON.parse(String(init!.body))).toEqual({ keepSaleId: 's1' });
  });

  it('lets editors dismiss but not merge', async () => {
    const fetchMock = mockApi(api(editor, { '/api/v1/admin/duplicates/d1/dismiss': () => ({ ...pair, status: 'dismissed' }) }));
    renderApp('/admin/duplicates');

    await userEvent.click(await screen.findByRole('button', { name: 'Kein Duplikat' }));
    expect(screen.queryByRole('button', { name: 'Diesen behalten, anderen entfernen' })).not.toBeInTheDocument();
    await waitFor(() => expect(calls(fetchMock, '/api/v1/admin/duplicates/d1/dismiss', 'POST')).toHaveLength(1));
  });
});
