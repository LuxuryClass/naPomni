import { useLayoutEffect, useRef } from 'react';

type SaveAction = 'create' | 'edit';

function animateSavedCard(card: HTMLElement, action: SaveAction) {
  // Обычное появление списка не должно задерживать эффект сохранения.
  for (const animation of card.getAnimations()) {
    if (animation instanceof CSSAnimation && animation.animationName === 'reminder-rise') {
      animation.finish();
    }
  }

  const delay = 180;
  if (action === 'create') {
    card.animate([
      { opacity: 0, transform: 'translateY(12px)' },
      { opacity: 1, transform: 'none' },
    ], { delay, duration: 480, easing: 'ease-out', fill: 'backwards' });
    return;
  }

  const base = getComputedStyle(card).backgroundColor;
  const highlight = '#e5f2ff';
  card.animate([
    { backgroundColor: base, easing: 'ease-in-out' },
    { backgroundColor: highlight, offset: 0.24 },
    { backgroundColor: highlight, offset: 0.4, easing: 'ease-in-out' },
    { backgroundColor: base },
  ], { delay, duration: 1400 });
}

async function collapseCard(card: HTMLElement) {
  // Вместе с последней карточкой убираем и заголовок группы.
  const group = card.closest<HTMLElement>('[data-reminder-group]');
  const target = group && group.querySelectorAll('[data-reminder-id]').length === 1 ? group : card;
  if (!target.parentElement) return;

  const gap = parseFloat(getComputedStyle(target.parentElement).rowGap) || 0;
  const height = target.getBoundingClientRect().height + 'px';
  target.inert = true;
  await target.animate([
    { opacity: 1, height, overflow: 'hidden' },
    { opacity: 0.6, height, overflow: 'hidden', offset: 0.4 },
    { opacity: 0, height: '0px', paddingBlock: '0px', overflow: 'hidden', marginBottom: `-${gap}px` },
  ], { duration: 500, easing: 'ease-in-out', fill: 'forwards' }).finished;
}

export function useReminderAnimations(editorOpen: boolean) {
  const columnsRef = useRef<HTMLDivElement>(null);
  const pending = useRef<{ id: string; action: SaveAction } | null>(null);

  function findCards(id: string, series = false) {
    const root = columnsRef.current;
    if (!root || window.matchMedia('(prefers-reduced-motion: reduce)').matches) return [];
    return Array.from(root.querySelectorAll<HTMLElement>(`[${series ? 'data-series-id' : 'data-reminder-id'}="${CSS.escape(id)}"]`));
  }

  function animateSave(id: string, action: SaveAction) {
    pending.current = { id, action };
  }

  // После закрытия формы React уже обновил список и карточки календаря.
  useLayoutEffect(() => {
    if (editorOpen || !pending.current) return;
    const { id, action } = pending.current;
    pending.current = null;
    const cards = findCards(id);
    if (action === 'create') cards[0]?.scrollIntoView({ block: 'nearest', behavior: 'instant' });
    cards.forEach(card => animateSavedCard(card, action));
  }, [editorOpen]);

  async function animateRemoval(id: string) {
    await Promise.allSettled(findCards(id, true).map(collapseCard));
  }

  return { columnsRef, animateSave, animateRemoval };
}
