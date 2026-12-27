import s from './UserAvatar.module.css';

interface Props {
  name: string;
  lastName: string;
  large?: boolean;
}

export function UserAvatar({ name, lastName, large }: Props) {
  const initials = (lastName.trim().charAt(0) + name.trim().charAt(0)).toUpperCase();
  return <span className={s.avatar} data-large={large} aria-hidden="true">{initials}</span>;
}
