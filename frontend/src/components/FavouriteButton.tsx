import { useTranslation } from 'react-i18next';
import { Link, useLocation } from 'react-router';
import { type FavouriteKind, useFavourites, useToggleFavourite } from '../api/account';
import { useMe } from '../api/auth';

interface Props {
  kind: FavouriteKind;
  id: string;
  name: string;
  /** Light text for dark backgrounds (sale detail header). */
  tone?: 'light' | 'dark';
}

/** Follow / unfollow a retailer, brand or store. Anonymous visitors get a link to sign in. */
export function FavouriteButton({ kind, id, name, tone = 'dark' }: Props) {
  const { t } = useTranslation();
  const location = useLocation();
  const { data: me, isPending } = useMe();
  const favourites = useFavourites();
  const toggle = useToggleFavourite();

  const base = 'inline-flex items-center gap-1.5 rounded-full px-3 py-1.5 text-sm font-semibold transition-colors disabled:opacity-50';
  const style = tone === 'light'
    ? 'border border-white/40 text-white hover:bg-white/10'
    : 'border border-line bg-white text-ink hover:border-coral';

  if (isPending) return null;
  if (!me) {
    return (
      <Link to={`/login?returnTo=${encodeURIComponent(location.pathname + location.search)}`} className={`${base} ${style}`}>
        <span aria-hidden="true">♡</span> {t('favourite.follow')}
      </Link>
    );
  }

  const followed = !!favourites.data?.[kind].some((f) => f.id === id);
  return (
    <button
      type="button"
      aria-pressed={followed}
      aria-label={followed ? t('favourite.unfollowNamed', { name }) : t('favourite.followNamed', { name })}
      disabled={toggle.isPending || favourites.isPending}
      onClick={() => toggle.mutate({ kind, id, on: !followed })}
      className={`${base} ${style} ${followed ? (tone === 'light' ? 'bg-white/15' : 'border-coral text-coral-dark') : ''}`}
    >
      <span aria-hidden="true">{followed ? '♥' : '♡'}</span> {followed ? t('favourite.following') : t('favourite.follow')}
    </button>
  );
}
