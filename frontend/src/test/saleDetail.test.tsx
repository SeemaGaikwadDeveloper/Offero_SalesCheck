import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { mockApi, saleDetail } from './mockApi';
import { renderApp } from './renderApp';

const id = '00000000-0000-7000-8000-000000000051';

describe('sale detail page', () => {
  it('shows discount, source link, last-checked time and stores', async () => {
    mockApi({ [`/api/v1/sales/${id}`]: () => saleDetail() });
    renderApp(`/sales/${id}`);

    expect(await screen.findByRole('heading', { level: 1, name: 'Winterschlussverkauf' })).toBeInTheDocument();
    const source = screen.getByRole('link', { name: /Zum Angebot beim Händler/ });
    expect(source).toHaveAttribute('href', 'https://example.com/sample/nordlicht-mode/sale-1');
    expect(source).toHaveAttribute('rel', expect.stringContaining('noopener'));
    expect(screen.getByText(/Zuletzt geprüft:/)).toBeInTheDocument();
    expect(screen.getByText('Fiktive Beispieldaten für die Entwicklung – kein echtes Angebot.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Nordlicht Mode Alexanderplatz' })).toHaveAttribute('href', '/stores/s1');
  });

  it('hides the store section for online-only sales', async () => {
    mockApi({ [`/api/v1/sales/${id}`]: () => saleDetail({ channel: 'online', stores: [] }) });
    renderApp(`/sales/${id}`);

    await screen.findByRole('heading', { level: 1 });
    expect(screen.queryByText('Teilnehmende Geschäfte')).not.toBeInTheDocument();
  });

  it('shows not found for unknown or expired sales', async () => {
    mockApi();
    renderApp(`/sales/${id}`);

    expect(await screen.findByRole('heading', { name: 'Seite nicht gefunden' })).toBeInTheDocument();
  });
});
