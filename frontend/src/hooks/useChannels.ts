import { useEffect, useState } from 'react';
import { fetchTeamChannels } from '../api/channels';
import type { ChannelTarget } from '../types';

interface ChannelState {
  teamId: string;
  items: ChannelTarget[];
  loading: boolean;
  error: string | null;
}

export function useChannels(teamId: string) {
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<ChannelState>({ teamId, items: [], loading: true, error: null });

  useEffect(() => {
    let active = true;
    setState({ teamId, items: [], loading: true, error: null });
    void fetchTeamChannels(teamId).then(
      items => {
        if (active) setState({ teamId, items, loading: false, error: null });
      },
      () => {
        if (active) setState({ teamId, items: [], loading: false, error: 'Не удалось загрузить Telegram-чат команды.' });
      },
    );
    // Игнорируем ответ предыдущей команды.
    return () => { active = false; };
  }, [teamId, attempt]);

  const current = state.teamId === teamId;
  return {
    chat: current ? state.items.find(item => item.type === 'Telegram') : undefined,
    loading: !current || state.loading,
    error: current ? state.error : null,
    reload: () => setAttempt(value => value + 1),
  };
}
