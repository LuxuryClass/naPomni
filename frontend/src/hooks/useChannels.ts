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
        if (active) setState({ teamId, items: [], loading: false, error: 'Не удалось загрузить чаты команды.' });
      },
    );
    // Поздний ответ предыдущей команды не должен заменять текущие чаты.
    return () => { active = false; };
  }, [teamId, attempt]);

  const current = state.teamId === teamId;
  return {
    items: current ? state.items : [],
    loading: !current || state.loading,
    error: current ? state.error : null,
    reload: () => setAttempt(value => value + 1),
  };
}
