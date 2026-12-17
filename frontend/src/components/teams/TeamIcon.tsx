import { IconTransportAirRocketRegular20 } from '@skbkontur/icons/IconTransportAirRocketRegular20';
import { IconDevCodeRegular20 } from '@skbkontur/icons/IconDevCodeRegular20';
import { IconStarRegular20 } from '@skbkontur/icons/IconStarRegular20';
import { IconBagBriefcaseRegular20 } from '@skbkontur/icons/IconBagBriefcaseRegular20';
import { IconHeartRegular20 } from '@skbkontur/icons/IconHeartRegular20';
import type { TeamIconName } from '../../types';

const icons = {
  rocket: IconTransportAirRocketRegular20,
  code: IconDevCodeRegular20,
  star: IconStarRegular20,
  briefcase: IconBagBriefcaseRegular20,
  heart: IconHeartRegular20,
};

export function TeamIcon({ icon, short }: { icon?: TeamIconName; short: string }) {
  const Icon = icon && Object.hasOwn(icons, icon) ? icons[icon] : null;
  return Icon ? <Icon align="none" /> : <>{short}</>;
}
