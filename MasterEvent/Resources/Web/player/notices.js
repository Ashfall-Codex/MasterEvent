import { EDGE, KEY_HIDDEN_ANNOUNCEMENT, LOCK, OP, PAGE_NOTICES_MAX, ROOM_VIEWS, SESSION_VIEWS, VIEW } from './constants.js';
import { can, locks } from './commands.js';
import { $, ARIA_LABEL, control, el, forget, icon, load, save, setAttr, setBusy, setText, setTitle, signed } from './dom.js';
import { syncControls } from './rows.js';
import { fmt, t } from './texts.js';

// Avis de la page : deux au plus, dans l'ordre de la vue en jeu.
// L'annonce masquée l'est par son numéro, que le plugin ne réutilise pas : le même texte renvoyé par le MJ
// revient, et l'annonce masquée le reste quand une vue hors séance l'a retirée un temps. Gardé dans l'onglet,
// comme la session : un F5 reprend la même session et ne doit pas la remontrer.
let hiddenAnnouncement = storedAnnouncement();

function storedAnnouncement() {
  const id = Number.parseInt(load(KEY_HIDDEN_ANNOUNCEMENT) ?? '', 10);
  return Number.isInteger(id) ? id : null;
}
const noticeParts = new WeakMap();

const isHidden = s => hiddenAnnouncement !== null && s.announcementId === hiddenAnnouncement;

function noticeSpec(k, tone, text, details, action) {
  return {
    k,
    make: () => {
      const node = el('div', 'p-notice p-notice-' + tone);
      const body = el('div', 'p-notice-body');
      const main = el('p', 'p-notice-text');
      const more = el('p', 'p-notice-details');
      body.append(main, more);
      const end = el('div', 'p-notice-end');
      node.append(body, end);
      noticeParts.set(node, { main, more, end });
      return node;
    },
    update: node => {
      const p = noticeParts.get(node);
      setText(p.main, text);
      setText(p.more, details);
      p.more.hidden = details === '';
      syncControls(p.end, action ? [action] : []);
    },
  };
}

function requestNotice(s) {
  const r = s.request;
  const noStat = r.statId == null && !r.missing;
  const hidden = r.threshold == null;
  let text;
  if (hidden) text = noStat ? t('PlayerView.RollRequestNoStatHidden') : fmt('RollRequest.BannerHidden', r.statName);
  else text = noStat ? fmt('PlayerView.RollRequestNoStatFmt', r.threshold) : fmt('RollRequest.Banner', r.statName, r.threshold);
  const details = [];
  if (r.missing) details.push(fmt('PlayerView.RollMissingStatFmt', r.statName));
  if (!hidden && r.statId != null && s.display.statTarget) details.push(t('PlayerView.RollHintTarget'));
  if (!hidden && s.lowerIsBetter) details.push(t('RollRequest.HintLower'));
  if (r.edge === EDGE.advantage) details.push(t('RollRequest.Advantage'));
  if (r.edge === EDGE.disadvantage) details.push(t('RollRequest.Disadvantage'));
  if (r.bonus !== 0) details.push(fmt(r.bonus > 0 ? 'RollRequest.BonusFmt' : 'RollRequest.MalusFmt', signed(r.bonus)));
  return noticeSpec('request', 'accent', text, details.join('\n'), {
    k: 'dismiss',
    make: () => control('btn btn-small', 'dismiss'),
    update: button => {
      setText(button, t('RollRequest.Dismiss'));
      setBusy(button, locks.has(LOCK.dismiss), !can(OP.selfDismiss));
    },
  });
}

function announcementNotice(text) {
  return noticeSpec('announcement', 'accent', fmt('PlayerView.AnnouncementFmt', text), '', {
    k: 'hide',
    make: () => {
      const button = control('icon-btn', 'hide-announcement');
      button.append(icon('close'));
      return button;
    },
    update: button => {
      setTitle(button, t('PlayerView.HideAnnouncement'));
      setAttr(button, ARIA_LABEL, t('PlayerView.HideAnnouncement'));
    },
  });
}

export function renderNotices(s) {
  const specs = [];
  if (ROOM_VIEWS.has(s.view) && s.request) specs.push(requestNotice(s));
  if (s.view === VIEW.reconnecting) specs.push(noticeSpec('reconnecting', 'warning', t('PlayerView.ReconnectingNotice'), '', null));
  if (SESSION_VIEWS.has(s.view) && s.announcement && !isHidden(s)) specs.push(announcementNotice(s.announcement));
  syncControls($('p-notices'), specs.slice(0, PAGE_NOTICES_MAX));
}

export function hideAnnouncement(id) {
  if (id === null) return;
  hiddenAnnouncement = id;
  save(KEY_HIDDEN_ANNOUNCEMENT, String(id));
}

export function forgetHiddenAnnouncement() {
  hiddenAnnouncement = null;
  forget(KEY_HIDDEN_ANNOUNCEMENT);
}

export function clearNotices() {
  syncControls($('p-notices'), []);
}
