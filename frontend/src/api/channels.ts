import type { ChannelTarget } from '../types';
import { CHANNELS_BY_TEAM } from '../mocks';

export async function fetchTeamChannels(teamId: string): Promise<ChannelTarget[]> {
  await new Promise<void>(resolve => setTimeout(resolve, 250));
  return (CHANNELS_BY_TEAM[teamId] ?? []).map(channel => ({ ...channel }));
}
