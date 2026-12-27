//! Desktop shortcuts for the Arena window: mouse side buttons, history keys, page jumps, refresh
//! and search focus. `HELP` feeds the in-app shortcut reference so the documented set cannot drift
//! from the handlers below. The game's own F6/F10 keys stay in the game; this window never claims
//! them. The linked MatchLab assistant window keeps its own shortcuts (F1/F5/F8, Ctrl+1…5, …).
use crate::model::{self, Modal, Page, State};
use rune::{Key, KeyEvent, Mods, PointerButton, Tx};

/// Shortcut reference shown in the help dialog (`Modal::Help`) and verified by `tests_platform`.
pub const HELP: [(&str, &str); 7] = [
    ("鼠标侧键 1 / 2", "后退 / 前进，与导航栏箭头一致。"),
    (
        "Alt+← / Alt+→ / Backspace",
        "后退 / 前进；Backspace 只在没有编辑文本时后退。",
    ),
    (
        "F1 / Esc",
        "打开或关闭本帮助；Esc 关闭当前弹窗或取消未发送的确认。",
    ),
    ("F5", "刷新当前页面：大厅与好友、本机牌库或谜题列表。"),
    (
        "Ctrl+F / F3",
        "把光标移到当前页面的搜索框（对战、牌库、排行、好友、禁选）。",
    ),
    (
        "Ctrl+1 … 9",
        "切换页面：首页、对战、牌库、谜题、数据、排行、好友、工具、赛事。",
    ),
    (
        "Enter",
        "确认默认操作：登录、发送约战、接受邀请；好友页刷新列表。",
    ),
];

fn plain(mods: &Mods) -> bool {
    !mods.cmd && !mods.ctrl && !mods.alt && !mods.logo
}

/// Page switched to by Ctrl+1 … Ctrl+8, in the navigation bar's order.
pub fn page_for_digit(c: char) -> Option<Page> {
    match c {
        '9' => Some(Page::Events),
        '1'..='8' => Some(Page::ALL[(c as u8 - b'1') as usize]),
        _ => None,
    }
}

/// Whether the current page renders the search input keyed `filter` (`rank::search`).
pub fn has_search(s: &State) -> bool {
    match s.page {
        Page::Play => !s.in_game(),
        Page::Library | Page::Rank | Page::Friends => true,
        _ => false,
    }
}

fn can_navigate(s: &State) -> bool {
    s.modal == Modal::None && !s.busy
}

fn go_back(s: &mut State) -> bool {
    if !can_navigate(s) || s.back.is_empty() {
        return false;
    }
    s.go_back();
    true
}

fn go_forward(s: &mut State) -> bool {
    if !can_navigate(s) || s.forward.is_empty() {
        return false;
    }
    s.go_next();
    true
}

/// Mouse side buttons (XButton1 = Back, XButton2 = Forward) bubbled to the window root. They are
/// always consumed so the platform never treats them as an unrelated click; history changes only
/// while no dialog is open, because the dialog owns input then (Esc closes it).
pub fn button(s: &mut State, button: PointerButton, tx: &mut Tx) -> bool {
    match button {
        PointerButton::Back => {
            if go_back(s) {
                tx.instant();
            }
            true
        }
        PointerButton::Forward => {
            if go_forward(s) {
                tx.instant();
            }
            true
        }
        _ => false,
    }
}

/// F5: reload whatever the current page lists, without ever changing the selected deck, mode or
/// pending invitation. Offline pages refresh locally; server pages only when the lobby is online.
fn refresh(s: &mut State) -> bool {
    if !can_navigate(s) {
        return false;
    }
    match s.page {
        Page::Library => {
            model::send("book");
            s.notice("正在刷新本机牌库…");
        }
        Page::Events => crate::events::refresh(s),
        Page::Puzzles => {
            model::send("puzzle\tlist");
            s.notice("正在刷新谜题列表…");
        }
        Page::Tools => {
            s.notice("工具页没有可刷新的列表；按 F1 查看全部快捷键。");
        }
        Page::Play | Page::Friends | Page::Rank | Page::Data | Page::Home => {
            if s.online() {
                model::send("refresh");
                s.notice("正在刷新大厅数据…");
            } else {
                s.notice("登录大厅后可刷新联机数据；牌库和谜题页可以离线刷新。");
            }
        }
    }
    true
}

/// Application-level key handler (`AppSpec::on_key`). Rune only delivers keys the focused control
/// did not consume, so Backspace/Alt+Left inside a focused search or login field edit text as
/// usual, while the same keys navigate from the page itself. The handler returns `true` only for
/// shortcuts it owns.
pub fn key(s: &mut State, event: &KeyEvent, tx: &mut Tx) -> bool {
    let mods = event.mods;
    // Esc closes the top transient layer and cancels unsent confirmations.
    if event.key == Key::Escape {
        if s.modal == Modal::Update {
            model::send("confirm\tcancel");
        }
        if s.modal == Modal::Backup {
            s.backup.close();
        }
        if s.modal == Modal::Login {
            s.ticket.clear_and_hide();
            s.remember_access = false;
        }
        s.modal = Modal::None;
        s.season_menu = false;
        s.last_info.clear();
        return true;
    }
    // History: dedicated browser keys, Alt+Left/Right and plain Backspace outside text editing.
    let back = event.key == Key::BrowserBack
        || (event.key == Key::Left && mods.alt && !mods.cmd && !mods.ctrl && !mods.logo)
        || (event.key == Key::Backspace && plain(&mods));
    if back {
        if go_back(s) {
            tx.instant();
        }
        return true;
    }
    let forward = event.key == Key::BrowserForward
        || (event.key == Key::Right && mods.alt && !mods.cmd && !mods.ctrl && !mods.logo);
    if forward {
        if go_forward(s) {
            tx.instant();
        }
        return true;
    }
    // F1 toggles the shortcut/help dialog on top of the current page.
    if event.key == Key::Function(1) && plain(&mods) {
        if s.events.isolated {
            return true;
        }
        if s.modal == Modal::Help {
            s.modal = Modal::None;
        } else if s.modal == Modal::None && !s.busy {
            s.modal = Modal::Help;
        }
        return true;
    }
    // F5 refreshes the current page's lists.
    if event.key == Key::Function(5) && plain(&mods) {
        return refresh(s);
    }
    // Ctrl+F or F3 puts the caret in the page's search box when it has one.
    let search = (event.is_command('f') && !mods.alt && !mods.shift && !mods.logo)
        || (event.key == Key::Function(3) && plain(&mods));
    if search {
        if !can_navigate(s) {
            return true;
        }
        if s.page == Page::Events && s.events.searching() {
            tx.focus("bp-search", true);
        } else if has_search(s) {
            tx.focus("filter", true);
        } else {
            s.notice("当前页面没有搜索框。");
        }
        return true;
    }
    // Existing shortcuts stay stable, Ctrl+9 opens the tournament page.
    if mods.cmd && !mods.alt && !mods.shift && !mods.logo {
        if let Key::Command(c) = &event.key {
            if let Some(page) = page_for_digit(*c) {
                if can_navigate(s) {
                    tx.instant();
                    s.jump(page);
                }
                return true;
            }
        }
    }
    // Enter confirms the default action of the focused context.
    if event.key == Key::Enter && plain(&mods) {
        if s.page == Page::Events && s.modal == Modal::None && s.events.searching() {
            s.events.search();
            return true;
        }
        if s.modal == Modal::Login {
            s.login();
            return true;
        }
        if matches!(s.modal, Modal::Challenge(..) | Modal::Answer(..)) {
            if let Some(command) = crate::social::modal_command(s) {
                model::send(&command);
            }
            s.modal = Modal::None;
            return true;
        }
        if s.modal == Modal::Help {
            s.modal = Modal::None;
            return true;
        }
        if s.modal == Modal::None && s.page == Page::Friends {
            model::send("refresh");
            return true;
        }
    }
    false
}
