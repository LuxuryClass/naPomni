import type { ChannelType } from './enums';

export interface ChannelTarget {
  channelTargetId: string;
  type: ChannelType;
  title: string;
  errorMessage: string | null;
}
