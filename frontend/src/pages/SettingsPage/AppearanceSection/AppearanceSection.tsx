import s from './AppearanceSection.module.css';

export function AppearanceSection() {
  return (
    <div className={s.options}>
      <h3>Тема оформления</h3>
      <p>
        <strong>Светлая</strong>
        Классическая светлая тема для комфортной работы
      </p>
    </div>
  );
}
