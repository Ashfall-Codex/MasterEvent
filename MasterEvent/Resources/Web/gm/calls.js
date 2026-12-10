import { ACTION_CALL, CALL_CLOSE, CALL_VERBS, OP_ROLL_CALL } from './constants.js';
import { command, isBusy, isLocked } from './commands.js';
import { $, ARIA_LABEL, control, el, icon, setAttr, setBusy, setData, setText } from './dom.js';
import { t } from './i18n.js';
import { reconcile, syncControls } from './reconcile.js';
import { app, can } from './state.js';

// Suivi des demandes de jet du MJ, au-dessus de l'historique. Les textes arrivent composés par le plugin,
// comme dans l'onglet Scène : la page ne fait que les poser.
const callLock = id => 'call:' + id;
const callParts = new WeakMap();

function closeButton() {
  const button = control('icon-btn', ACTION_CALL);
  button.append(icon('close'));
  return button;
}

function patchCall(node, c) {
  let parts = node ? callParts.get(node) : null;
  if (!parts) {
    node = el('li', 'call');
    parts = { head: el('div', 'call-head'), body: el('div', 'call-body'), actions: el('div', 'call-actions'), sig: null };
    node.append(parts.head, parts.body, parts.actions);
    callParts.set(node, parts);
  }
  const sig = JSON.stringify([c.summary, c.conditions, c.entries]);
  if (sig !== parts.sig) {
    parts.sig = sig;
    const entries = el('ul', 'call-entries');
    for (const entry of c.entries) {
      const row = el('li', 'call-entry');
      row.append(el('span', 'call-name', entry.name), el('span', 'call-state is-' + entry.state, entry.text));
      entries.append(row);
    }
    parts.body.replaceChildren(
      el('p', 'call-summary', c.summary),
      ...(c.conditions ? [el('p', 'call-conditions', c.conditions)] : []),
      entries,
    );
  }

  const { busy, refused } = c;
  syncControls(parts.head, [
    { k: 'title', make: () => el('span', 'call-title'), update: title => setText(title, c.title) },
    {
      k: CALL_CLOSE,
      make: closeButton,
      update: button => {
        setAttr(button, ARIA_LABEL, t('RollCall.Close'));
        setBusy(button, busy, refused);
        setData(button, { ref: c.id, verb: CALL_CLOSE });
      },
    },
  ]);
  syncControls(parts.actions, c.verbs.map(verb => ({
    k: verb,
    make: () => control('btn btn-small', ACTION_CALL),
    update: button => {
      setText(button, t(CALL_VERBS[verb]));
      setBusy(button, busy, refused);
      setData(button, { ref: c.id, verb });
    },
  })));
  return node;
}

// Masqué, le contenu privé quitte aussi le DOM, comme la file et les jets.
export function renderCalls(s) {
  const calls = app.privateHidden ? [] : s.calls;
  $('list-calls').hidden = calls.length === 0;
  // L'état occupé entre dans la ligne : sans lui, la fin d'une commande ne la ferait pas redessiner.
  const refused = !can(OP_ROLL_CALL);
  reconcile($('list-calls'), calls.map(c => ({ ...c, busy: isBusy(callLock(c.id)), refused })), c => c.id, patchCall);
}

export function onCall(button) {
  const { ref, verb } = button.dataset;
  if (!ref || !verb || isLocked(callLock(ref))) return;
  command(OP_ROLL_CALL, { ref, kind: verb }, {
    label: button.getAttribute(ARIA_LABEL) || button.textContent,
    lock: callLock(ref),
  });
}
