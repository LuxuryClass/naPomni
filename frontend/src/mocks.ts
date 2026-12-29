// src/mocks.ts
import { occurrenceKey } from './types/reminder';
import { dayKey, localDateTime } from './utils/date';
import type { ChannelTarget, Reminder, Team } from './types';

export const DEMO_ADMIN = { email: 'aboba@kontur.skb', name: 'Абоба' };

export const DEMO_ADMIN_TEAM_IDS = ['platform', 'it'];
export const DEMO_TEAMS: Omit<Team, "role">[] = [
  { id: 'platform',   name: 'Платформа',   short: 'П',  color: 'var(--team-blue)' },
  { id: 'accounting', name: 'Бухгалтерия', short: 'Б',  color: 'var(--team-purple)' },
  { id: 'it',         name: 'ИТ',          short: 'И',  color: 'var(--team-green)' },
  { id: 'marketing',  name: 'Маркетинг',   short: 'М',  color: 'var(--team-orange)' },
  { id: 'sales',      name: 'Продажи',     short: 'П',  color: 'var(--team-teal)' },
  { id: 'hr',         name: 'HR',          short: 'HR', color: 'var(--team-pink)' },
];

// Демонстрационные чаты для проверки формы; реальные подключения пока не загружаются.
export const CHANNELS_BY_TEAM: Record<string, ChannelTarget[]> = {
  platform: [
    { channelTargetId: 'platform-general', type: 'Telegram', title: 'Платформа — общий чат', errorMessage: null },
  ],
  it: [
    { channelTargetId: 'it-general', type: 'Telegram', title: 'ИТ — общий чат', errorMessage: null },
  ],
};

const at = (days: number, hour: number, minute = 0): string => {
  const d = new Date();
  d.setDate(d.getDate() + days);
  d.setHours(hour, minute, 0, 0);
  return localDateTime(d);
};

const timeZoneId = Intl.DateTimeFormat().resolvedOptions().timeZone;
const defaults = { version: 1, timeZoneId, repeatUnit: null, repeatEvery: null, nextFireAt: null };

export const SEED_REMINDERS: Reminder[] = [
  { ...defaults, reminderId: 'r13', title: 'Отправить приглашения на демо', description: 'Добавить ссылку на встречу и отправить приглашения участникам.', startLocal: at(0, 15, 30), teamId: 'marketing' },
  { ...defaults, reminderId: 'r14', title: 'Проверить стенд перед показом', description: 'Открыть стенд под демо-пользователем и проверить сценарий показа.', startLocal: at(1, 10, 15), teamId: 'it' },
  { ...defaults, reminderId: 'r12', title: 'Проверить расписание команды', description: 'Сверить даты на этой неделе.', startLocal: at(0, 9), teamId: 'platform', repeatUnit: 'Week', repeatEvery: 1 },
  { ...defaults, reminderId: 'r1', title: 'Отправить отчёт по SLA', description: 'Квартальный отчёт по SLA: собрать метрики у дежурных и выложить в общий чат.', startLocal: at(1, 9), teamId: 'platform' },
  { ...defaults, reminderId: 'r2', title: 'Продлить лицензии Figma', description: 'Оплатить продление на год, пока редакторам не отключили доступ.', startLocal: at(2, 10), teamId: 'it' },
  { ...defaults, reminderId: 'r3', title: 'Квартальная сверка расходов', description: 'Сверить бюджет команды с бухгалтерией до закрытия квартала.', startLocal: at(21, 11), teamId: 'accounting' },
  { ...defaults, reminderId: 'r4', title: 'Проверить резервные копии', description: 'Убедиться, что ночные бэкапы восстанавливаются на тестовом стенде.', startLocal: at(4, 9, 30), teamId: 'it' },
  { ...defaults, reminderId: 'r5', title: 'Обновить регламенты', description: 'Актуализировать регламенты дежурств и эскалаций.', startLocal: at(8, 15), teamId: 'platform' },
  { ...defaults, reminderId: 'r6', title: 'Ревизия доступов', description: 'Проверить доступы подрядчиков, отключить неактивные учётные записи.', startLocal: at(13, 12), teamId: 'hr' },
  { ...defaults, reminderId: 'r7', title: 'Запустить опрос команды', description: 'Ежеквартальный опрос удовлетворённости процессами.', startLocal: at(27, 10), teamId: 'hr' },
  { ...defaults, reminderId: 'r8', title: 'Обновить прайс-лист', description: 'Согласовать новые цены с продажами и опубликовать.', startLocal: at(35, 14), teamId: 'sales' },
  { ...defaults, reminderId: 'r9', title: 'Обновить SSL-сертификаты', description: 'Перевыпустить сертификаты на внутренних доменах.', startLocal: at(-2, 10), teamId: 'it' },
  { ...defaults, reminderId: 'r10', title: 'Подготовить ретро', description: 'Собрать темы для ретроспективы спринта.', startLocal: at(-6, 16), teamId: 'platform' },
  { ...defaults, reminderId: 'r11', title: 'Свести отчёт по найму', description: 'Отчёт для HR-директора по воронке найма за месяц.', startLocal: at(-15, 11), teamId: 'hr' },
];

export const SEED_COMPLETED = new Set([occurrenceKey('r12', dayKey(new Date()))]);
