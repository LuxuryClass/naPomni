import { useCallback } from 'react';
import { fetchTeamChannels } from '../api/channels';
import { errorMessage } from '../api/client';
import { useAsync } from './useAsync';

export function useChannels(teamId: string) {
  const load = useCallback((signal: AbortSignal) => fetchTeamChannels(teamId, signal), [teamId]);
  const { state, reload } = useAsync(load);
  return {
    chat: !state.loading && state.ok ? state.data.find(item => item.type === 'Telegram') : undefined,
    loading: state.loading,
    error: !state.loading && !state.ok ? errorMessage(state.error, 'Не удалось загрузить Telegram-чат команды.') : null,
    reload,
  };
}
