import { lazy, Suspense, type ComponentProps } from 'react';

// Leaflet is ~150 kB; load it only on pages that show a map.
const StoreMap = lazy(() => import('./StoreMap'));

export function LazyStoreMap(props: ComponentProps<typeof StoreMap>) {
  return (
    <Suspense fallback={<div className={`animate-pulse rounded-2xl bg-ink/5 ${props.className ?? 'h-72'}`} />}>
      <StoreMap {...props} />
    </Suspense>
  );
}
