import { Link } from 'react-router';

export function Logo() {
  return (
    <Link to="/" className="group inline-flex items-baseline gap-0.5" aria-label="Offero">
      <span className="font-display text-2xl font-semibold tracking-tight text-ink">offero</span>
      <span aria-hidden className="h-2 w-2 rounded-full bg-coral transition-transform group-hover:scale-125" />
    </Link>
  );
}
