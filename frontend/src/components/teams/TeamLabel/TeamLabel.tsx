import s from './TeamLabel.module.css';

interface Props {
  name: string;
  color: string;
}

export function TeamLabel({ name, color }: Props) {
  return (
    <span className={s.label}>
      <span
        className={s.dot}
        style={{ backgroundColor: color }}
        aria-hidden="true"
      />
      {name}
    </span>
  )
}