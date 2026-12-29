import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { mockApi } from './mockApi';
import { renderApp } from './renderApp';

describe('app shell', () => {
  it('renders the German home page by default', async () => {
    mockApi();
    renderApp('/');

    expect(screen.getByRole('heading', { level: 1, name: /Mode-Sales in Berlin/ })).toBeInTheDocument();
    expect(await screen.findByText('API online · v0.1.0 · Development')).toBeInTheDocument();
    expect(document.documentElement.lang).toBe('de');
  });

  it('switches the interface to English', async () => {
    mockApi();
    renderApp('/');

    await userEvent.click(screen.getByRole('button', { name: 'en' }));

    expect(screen.getByRole('heading', { level: 1, name: /Fashion sales in Berlin/ })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'en' })).toHaveAttribute('aria-pressed', 'true');
    expect(localStorage.getItem('offero.lang')).toBe('en');
  });

  it('shows when the API is unreachable', async () => {
    mockApi({ '/api/v1/system/info': () => new Response('', { status: 503 }) });
    renderApp('/');

    expect(await screen.findByText('API nicht erreichbar')).toBeInTheDocument();
  });

  it('routes a postcode search to the sales page', async () => {
    mockApi();
    const { location } = renderApp('/');

    await userEvent.type(screen.getByLabelText('Postleitzahl oder Stadtteil'), '10115');
    await userEvent.click(screen.getByRole('button', { name: 'Sales finden' }));

    expect(location.current?.pathname).toBe('/sales');
    expect(location.current?.search).toBe('?city=berlin&postcode=10115');
  });

  it('shows a not-found page for unknown routes', () => {
    mockApi();
    renderApp('/nope');

    expect(screen.getByRole('heading', { name: 'Seite nicht gefunden' })).toBeInTheDocument();
  });
});
