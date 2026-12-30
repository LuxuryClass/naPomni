import { IconBookNotepadRegular24 } from '@skbkontur/icons/IconBookNotepadRegular24';
import { IconSecurityShieldRegular24 } from '@skbkontur/icons/IconSecurityShieldRegular24';
import { IconGovLawScalesRegular24 } from '@skbkontur/icons/IconGovLawScalesRegular24';
import { dependencies, version } from '../../../../package.json';
import s from './AboutSection.module.css';

export function AboutSection() {
  return (
    <>
      <div className={s.info}>
        <img src="/logo.png" alt="" />
        <strong>Контур <span>Напоминания</span></strong>
        <p>Сервис для управления командными напоминаниями</p>
        <div>Версия приложения <span>{version}</span></div>
      </div>
      <div className={s.documents}>
        <details>
          <summary><IconBookNotepadRegular24 />Условия использования</summary>
          <p>Документ пока не опубликован.</p>
        </details>
        <details>
          <summary><IconSecurityShieldRegular24 />Политика конфиденциальности</summary>
          <p>Документ пока не опубликован.</p>
        </details>
        <details>
          <summary><IconGovLawScalesRegular24 />Лицензии сторонних компонентов</summary>
          <p>Сведения о лицензиях на страницах пакетов в npm</p>
          {Object.keys(dependencies).map(name => (
            <a key={name} href={`https://www.npmjs.com/package/${name}`} target="_blank" rel="noreferrer">{name}</a>
          ))}
        </details>
      </div>
    </>
  );
}
