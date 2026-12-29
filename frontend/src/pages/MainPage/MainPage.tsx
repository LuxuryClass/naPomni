import { useReminderFilters } from '../../hooks/useReminderFilters';
import { errorMessage } from '../../api/client';
import { useReminderGroups } from '../../hooks/useReminderGroups';
import { useReminderModals } from '../../hooks/useReminderModals';
import { useAppLayout, type ReminderView } from '../../components/layout/AppLayout';
import { ReminderFormModal } from '../../components/reminders/ReminderFormModal/ReminderFormModal';
import { IconCalendarRegular32 } from '@skbkontur/icons/IconCalendarRegular32';
import { IconPlusRegular16 } from '@skbkontur/icons/IconPlusRegular16';
import { IconSearchLoupeRegular20 } from '@skbkontur/icons/IconSearchLoupeRegular20';
import { IconFoldersRegular64 } from "@skbkontur/icons/IconFoldersRegular64";
import { Button, Input, Loader, Tabs } from '@skbkontur/react-ui';
import { CalendarPanel } from '../../components/calendar/CalendarPanel/CalendarPanel';
import { ReminderCard } from '../../components/reminders/ReminderCard/ReminderCard';
import { ReminderDetailsModal } from '../../components/reminders/ReminderDetailsModal/ReminderDetailsModal';
import { useReminderAnimations } from '../../hooks/useReminderAnimations';
import type { ReminderOccurrence, ReminderDraft } from '../../types';
import s from './MainPage.module.css';

export function MainPage() {
  const { teams, activeTeam, reminders, query, setQuery, view, setView, show } = useAppLayout();
  const { items, loading, error, reload, save, toggleCompletion, remove, loadMonth, nextMonth, archiveIds } = reminders;
  const activeTeamId = activeTeam?.id;
  const { visible, teamsById, searching } = useReminderFilters(items, teams, activeTeamId, query);
  const groups = useReminderGroups(visible, reminders.today, archiveIds)[view];
  const { viewedReminder, form, openCreate, openDetails, openEdit, close } = useReminderModals(items, show);
  const { columnsRef, animateSave, animateRemoval } = useReminderAnimations(Boolean(form));

  const handleSubmit = async (draft: ReminderDraft) => {
    const editing = form?.initial;
    try {
      const id = await save(draft, editing ?? undefined);
      animateSave(id, editing ? 'edit' : 'create');
      show(editing ? 'Напоминание обновлено' : 'Напоминание добавлено');
    } catch (e) {
      show(errorMessage(e, 'Не удалось сохранить напоминание'));
      throw e;
    }
  };

  const handleComplete = async (id: string) => {
    const reminder = items.find(item => item.id === id);
    if (!reminder) return;
    try {
      await toggleCompletion(reminder);
    } catch (e) {
      show(errorMessage(e, 'Не удалось изменить статус напоминания'));
    }
  };

  const renderCards = (reminders: ReminderOccurrence[]) =>
    reminders.map((reminder, index) => (
      <ReminderCard
        key={reminder.id}
        reminder={reminder}
        team={teamsById.get(reminder.teamId)}
        index={index}
        onOpen={openDetails}
        onComplete={handleComplete}
      />
    ));

  return (
    <>
      <header className={s.header} data-modal-open={Boolean(viewedReminder || form)}>
        <div className={s.headerTop}>
          <h1 title={activeTeam?.name}>{activeTeam?.name ?? 'Все напоминания'}</h1>
          <div className={s.spacer} />
          <Button className="kontur-accent" size="medium" use="accent" icon={<IconPlusRegular16 />} disabled={!teams.length} onClick={openCreate}><span className={s.createLabel}>Создать напоминание</span></Button>
        </div>
        <div className={s.search}>
          <Input
            size="medium"
            value={query}
            onValueChange={setQuery}
            placeholder="Найти напоминание"
            rightIcon={<IconSearchLoupeRegular20 align="none" />}
            width="100%"
          />
        </div>
      </header>

      {loading ? (
        <div className={s.state}>
          <Loader active caption="Загружаем напоминания"><div className={s.stateBox} /></Loader>
        </div>
      ) : error ? (
        <div className={s.state}>
          <p>{error}</p>
          <Button onClick={reload}>Повторить</Button>
        </div>
      ) : (
        <div ref={columnsRef} className={s.columns}>
          <section className={s.list}>
            <Tabs<ReminderView> value={view} onValueChange={setView} indicatorClassName={s.viewIndicator}>
              <Tabs.Tab className={s.viewTab} id="active" style={{ paddingBlock: 0, marginRight: 20 }}>Активные</Tabs.Tab>
              <Tabs.Tab className={s.viewTab} id="archive" style={{ paddingBlock: 0, marginLeft: 0 }}>Архив</Tabs.Tab>
            </Tabs>
            {view === 'archive' && !searching && groups.length === 0 ? (
              <section className={s.emptyArchive}>
                <IconFoldersRegular64 aria-hidden="true" />
                <h2>Нет архивных напоминаний</h2>
                <p>{activeTeam ? 'Для этой команды пока что нет архивных напоминаний.' : 'Пока ни у одной команды нет архивных напоминаний.'}</p>
              </section>
            ) : groups.length === 0 ? (
              <div className={s.state}>
                <IconCalendarRegular32 color="#9AA0A8" align="none" />
                <p>{!teams.length ? 'Создайте команду, чтобы добавить первое напоминание.' : searching
                  ? 'Ничего не найдено. Измените запрос или фильтр.'
                  : 'Пока нет активных напоминаний.'}</p>
              </div>
            ) : (
              groups.map(({ key, title, reminders }) => (
                <section key={key} data-reminder-group
                  className={key === 'today' ? s.todayGroup : view === 'active' ? s.upcomingGroup : undefined}>
                  <h2 className={s.groupTitle}>{title}</h2>
                  <div className={s.groupItems}>{renderCards(reminders)}</div>
                </section>
              ))
            )}
            {view === 'active' && nextMonth !== undefined && teams.length > 0 && (
              <Button loading={reminders.updating} onClick={() => loadMonth(new Date(nextMonth))}>
                Показать ещё за {new Date(nextMonth).toLocaleDateString('ru-RU', { month: 'long', year: 'numeric' })}
              </Button>
            )}
          </section>

          <CalendarPanel
            onMonthChange={loadMonth}
            reminders={visible}
            teams={teams}
            onOpenReminder={openDetails}
            onCompleteReminder={handleComplete}
          />
        </div>
      )}

      {viewedReminder && (
        <ReminderDetailsModal
          key={viewedReminder.id}
          reminder={viewedReminder}
          team={teamsById.get(viewedReminder.teamId)}
          onClose={close}
          onEdit={openEdit}
          onComplete={handleComplete}
          onDelete={async id => {
            await remove(viewedReminder, () => {
              close();
              return animateRemoval(id);
            });
            show('Напоминание удалено');
          }}
        />
      )}

      {form && (
        <ReminderFormModal
          teams={teams}
          initial={form.initial}
          defaultTeamId={activeTeamId}
          onClose={close}
          onSubmit={handleSubmit}
        />
      )}
    </>
  );
}
