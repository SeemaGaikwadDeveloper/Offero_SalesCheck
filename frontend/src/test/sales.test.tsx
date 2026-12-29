import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { mockApi, problem, saleItem, searchResult } from './mockApi';
import { renderApp } from './renderApp';

const salesCalls = (fetchMock: ReturnType<typeof mockApi>) =>
  fetchMock.mock.calls
    .map(([input]) => new URL(String(input), 'http://localhost'))
    .filter((url) => url.pathname === '/api/v1/sales');

describe('sales page', () => {
  it('lists sales with discount, type, distance and sample badge', async () => {
    mockApi({ '/api/v1/sales': () => searchResult([saleItem()]) });
    renderApp('/sales');

    const card = (await screen.findByRole('link', { name: 'Winterschlussverkauf' })).closest('article')!;
    expect(within(card).getByText('bis zu 50 %')).toBeInTheDocument();
    expect(within(card).getByText('Saisonschlussverkauf')).toBeInTheDocument();
    expect(within(card).getByText('1,2 km entfernt')).toBeInTheDocument();
    expect(within(card).getByText('Beispieldaten')).toBeInTheDocument();
    expect(screen.getByText('1 Sale')).toBeInTheDocument();
  });

  it('turns filter clicks into URL state and API parameters', async () => {
    const fetchMock = mockApi({ '/api/v1/sales': () => searchResult([saleItem()]) });
    const { location } = renderApp('/sales');
    await screen.findByRole('link', { name: 'Winterschlussverkauf' });

    await userEvent.click(screen.getByRole('checkbox', { name: /Flash-Sale/ }));

    expect(location.current?.search).toBe('?saleTypes=flash');
    await waitFor(() => expect(salesCalls(fetchMock).at(-1)?.searchParams.getAll('saleTypes')).toEqual(['flash']));
  });

  it('converts "ends within" days into an absolute endsBefore', async () => {
    const fetchMock = mockApi();
    renderApp('/sales?endsWithinDays=3');

    await waitFor(() => expect(salesCalls(fetchMock).length).toBeGreaterThan(0));
    const endsBefore = salesCalls(fetchMock)[0]!.searchParams.get('endsBefore');
    const diffDays = (new Date(endsBefore!).getTime() - Date.now()) / 86_400_000;
    expect(diffDays).toBeGreaterThan(2.9);
    expect(diffDays).toBeLessThan(3.1);
  });

  it('searches by postcode and drops coordinates', async () => {
    const fetchMock = mockApi();
    const { location } = renderApp('/sales?lat=52.5&lng=13.4');

    const input = await screen.findByLabelText('Postleitzahl');
    await userEvent.type(input, '10178');
    await userEvent.click(screen.getByRole('button', { name: 'Suchen' }));

    expect(location.current?.search).toBe('?postcode=10178');
    await waitFor(() => expect(salesCalls(fetchMock).at(-1)?.searchParams.get('postcode')).toBe('10178'));
  });

  it('validates the postcode before searching', async () => {
    mockApi();
    const { location } = renderApp('/sales');

    await userEvent.type(await screen.findByLabelText('Postleitzahl'), '123');
    await userEvent.click(screen.getByRole('button', { name: 'Suchen' }));

    expect(await screen.findByText('Bitte gib eine 5-stellige Postleitzahl ein.')).toBeInTheDocument();
    expect(location.current?.search).toBe('');
  });

  it('explains an unknown postcode returned by the API', async () => {
    mockApi({ '/api/v1/sales': () => problem(400, { postcode: ['Postcode 99999 could not be found.'] }) });
    renderApp('/sales?postcode=99999');

    expect(await screen.findByText('Diese Postleitzahl konnten wir nicht finden.')).toBeInTheDocument();
  });

  it('shows an empty state', async () => {
    mockApi();
    renderApp('/sales');

    expect(await screen.findByText('Keine Sales gefunden')).toBeInTheDocument();
  });

  it('pages through results', async () => {
    mockApi({ '/api/v1/sales': (url) => searchResult([saleItem()], { total: 45, page: Number(url.searchParams.get('page') ?? 1) }) });
    const { location } = renderApp('/sales');

    await userEvent.click(await screen.findByRole('button', { name: 'Weiter' }));

    expect(location.current?.search).toBe('?page=2');
    expect(await screen.findByText('Seite 2 von 3')).toBeInTheDocument();
  });
});
