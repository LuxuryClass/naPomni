import { useCallback } from 'react';
import { useDemoAuth } from '../api/auth';
import { fetchTeamChannels as fetchDemoChannels } from '../api/channels';
import { fetchTeamChannels } from '../api/channelRequests';
import { errorMessage } from '../api/client';
import { useAsync } from './useAsync';

export function useChannels(teamId: string) {
  const load = useCallback(
    (signal: AbortSignal) => teamId ? (useDemoAuth ? fetchDemoChannels : fetchTeamChannels)(teamId, signal) : Promise.resolve([]),
    [teamId],
  );
  const { state, reload } = useAsync(load);
  return {
    chat: !state.loading && state.ok ? state.data.find(item => item.type === 'Telegram') : undefined,
    loading: state.loading,
    error: !state.loading && !state.ok ? errorMessage(state.error, 'Не удалось загрузить Telegram-чат команды.') : null,
    reload,
  };
}
