import { useState } from 'react';
import { ThemeContext, ThemeFactory } from '@skbkontur/react-ui';
import { AppearanceSection } from './AppearanceSection/AppearanceSection';
import { AboutSection } from './AboutSection/AboutSection';
import { IconPeople1Regular32 } from '@skbkontur/icons/IconPeople1Regular32';
import { IconToolPencilRegular32 } from '@skbkontur/icons/IconToolPencilRegular32';
import { IconInfoCircleRegular32 } from '@skbkontur/icons/IconInfoCircleRegular32';
import { IconQuestionCircleRegular32 } from '@skbkontur/icons/IconQuestionCircleRegular32';
import { useAppLayout } from '../../components/layout/AppLayout';
import { ConfirmModal } from '../../components/ConfirmModal';
import { useUnsavedChanges } from '../../hooks/useUnsavedChanges';
import { ProfileForm } from './ProfileForm/ProfileForm';
import { PasswordSection } from './PasswordSection/PasswordSection';
import { AccountSection } from './AccountSection/AccountSection';
import s from './SettingsPage.module.css';

const sections = [
  { title: 'Профиль', icon: IconPeople1Regular32 },
  { title: 'Внешний вид', icon: IconToolPencilRegular32 },
  { title: 'О сервисе', icon: IconInfoCircleRegular32 },
  { title: 'Помощь', icon: IconQuestionCircleRegular32 },
];

const settingsTheme = ThemeFactory.create({
  inputFontSizeLarge: '18px',
  inputLineHeightLarge: '24px',
  inputPaddingYLarge: '13px',
  btnFontSizeLarge: '20px',
  btnLineHeightLarge: '24px',
  btnPaddingYLarge: '13px',
});

export function SettingsPage() {
  const { user } = useAppLayout();
  const [section, setSection] = useState(sections[0]);
  const [edited, setDraft] = useState<Pick<typeof user, 'name' | 'lastName'> | null>(null);
  const draft = edited ?? { name: user.name, lastName: user.lastName };
  const dirty = draft.name !== user.name || draft.lastName !== user.lastName;
  const reset = () => setDraft(null);
  const { confirmExit, requestAction, stay, leave } = useUnsavedChanges(dirty, reset);

  function leaveProfile(action: () => void) {
    requestAction(() => {
      reset();
      action();
    });
  }

  return (
    <div className={s.settings} data-modal-open={confirmExit} data-about={section === sections[2]}>
      <nav className={s.menu} aria-label="Настройки">
        <h1>Настройки</h1>
        {sections.map(item => (
          <button key={item.title} type="button" aria-current={section === item ? 'true' : undefined}
            onClick={() => item !== section && leaveProfile(() => setSection(item))}>
            <item.icon align="none" />
            {item.title}
          </button>
        ))}
      </nav>
      <section key={section.title} className={s.content}>
        <h2>{section.title}</h2>
        {section === sections[1] && <AppearanceSection />}
        {section === sections[2] && <AboutSection />}
        {section === sections[0] && (
          <ThemeContext.Provider value={settingsTheme}>
            <ProfileForm draft={draft} onChange={setDraft} dirty={dirty} onReset={reset} />
            <PasswordSection />
            <AccountSection requestAction={leaveProfile} />
          </ThemeContext.Provider>
        )}
      </section>
      {confirmExit && (
        <ConfirmModal title="Остались несохранённые изменения" large centered width={700} tone="danger"
          actionsClassName={`kontur-danger ${s.warningActions}`}
          confirmText="Закрыть" cancelText="Остаться" onConfirm={leave} onCancel={stay}>
          <p className={s.warning}>Вы точно хотите покинуть страницу? Несохранённые изменения будут потеряны.</p>
        </ConfirmModal>
      )}
    </div>
  );
}
