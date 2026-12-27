//! Desktop-platform UX tests: mouse side buttons, keyboard shortcuts, refresh/search/help and the
//! pending-invitation layout that keeps the deck picker usable while waiting for a friend.
//! Kept separate from `tests.rs` so the arena regression suite and this new behaviour stay clear.
use crate::model::{self, clear_sent, sent, Modal, Page, State};
use crate::preview;
use rune::rune_json::Value;
use rune::{Env, Key, KeyEvent, Mods, PointerButton, Runtime, SecretInput, TextEdit};

fn frame(rt: &mut Runtime<State>) {
    for _ in 0..26 {
        rt.frame(1. / 60.);
    }
}

fn press(rt: &mut Runtime<State>, name: &str) {
    let (x, y) = rt
        .find(name)
        .unwrap_or_else(|| panic!("not displayed: {name}"));
    rt.pointer_down(x, y);
    rt.pointer_up(x, y);
    frame(rt);
}

fn rt(online: bool) -> Runtime<State> {
    let mut state = State::default();
    if online {
        preview::sample(&mut state);
    }
    rt_with(state, 1360., 838.)
}

fn rt_with(state: State, w: f32, h: f32) -> Runtime<State> {
    let mut rt = Runtime::new(
        state,
        crate::ui::view,
        (w, h),
        Env {
            system_dark: true,
            scale: 1.,
        },
    );
    // The real window installs the same handler through `AppSpec::on_key`.
    rt.on_key = Some(crate::shortcuts::key);
    frame(&mut rt);
    rt
}

fn key(rt: &mut Runtime<State>, key: Key, mods: Mods) {
    rt.key(KeyEvent { key, mods });
    frame(rt);
}

fn ctrl() -> Mods {
    Mods {
        cmd: true,
        ctrl: true,
        ..Mods::default()
    }
}

fn el(rt: &Runtime<State>, key: &str) -> rune::ElementInfo {
    rt.elements()
        .into_iter()
        .find(|e| e.key.as_deref() == Some(key))
        .unwrap_or_else(|| panic!("not displayed: {key}"))
}

/// The focused element's key. `Runtime::focused_key` is only forwarded to Rune's own unit tests,
/// so external QA tests read the focus flag straight from the presented elements.
fn focused(rt: &Runtime<State>) -> Option<String> {
    rt.elements()
        .into_iter()
        .find(|e| e.focused)
        .and_then(|e| e.key)
}

fn all_text(rt: &Runtime<State>) -> String {
    rt.elements()
        .into_iter()
        .filter_map(|e| e.text)
        .collect::<Vec<_>>()
        .join("\n")
}

/// A keyed control must be a button, fully inside the window, and not clipped by any ancestor.
fn visible_button(rt: &Runtime<State>, key: &str, w: f32, h: f32) -> [f32; 4] {
    let e = el(rt, key);
    let r = e.rect;
    assert_eq!(e.role, "button", "{key} should be a button");
    assert!(
        r[2] > 0.
            && r[3] > 0.
            && r[0] >= -0.6
            && r[1] >= -0.6
            && r[0] + r[2] <= w + 0.6
            && r[1] + r[3] <= h + 0.6,
        "{key} leaves the {w}x{h} window: {r:?}"
    );
    assert!(
        (e.target[2] - r[2]).abs() < 0.6 && (e.target[3] - r[3]).abs() < 0.6,
        "{key} is clipped at {w}x{h}: rect {r:?}, visible {:?}",
        e.target
    );
    r
}

fn set_value_field(value: &mut Value, key: &str, field: Value) {
    if let Some(entries) = value.as_object_mut() {
        if let Some(slot) = entries.iter_mut().rev().find(|(k, _)| k == key) {
            slot.1 = field;
        } else {
            entries.push((key.to_owned(), field));
        }
    }
}

fn set_field(s: &mut State, key: &str, value: Value) {
    set_value_field(&mut s.desk, key, value);
}

/// Overlay a pending invitation onto the sample lobby desk, as the linked assistant publishes it.
fn invite_desk(s: &mut State, invite: &str, incoming: bool, assigned: bool, self_ready: bool) {
    for (key, value) in [
        ("invite", Value::String(invite.to_owned())),
        ("incoming", Value::Bool(incoming)),
        ("assigned", Value::Bool(assigned)),
        ("self_ready", Value::Bool(self_ready)),
        ("other_ready", Value::Bool(false)),
        ("opponent", Value::String("暮色行者".to_owned())),
        // 2026-12-26 02:30 Beijing time, used only for the "valid until" hint.
        ("invite_expires", Value::Int(1_798_223_400_000)),
    ] {
        set_field(s, key, value);
    }
}

fn clear_picks(s: &mut State) {
    if let Some(decks) = s.desk.get_mut("decks").and_then(Value::as_array_mut) {
        for deck in decks {
            set_value_field(deck, "selected", Value::Bool(false));
        }
    }
}

#[test]
fn mouse_side_buttons_navigate_history_like_the_nav_arrows() {
    let mut r = rt(true);
    for page in [Page::Play, Page::Library, Page::Rank] {
        press(&mut r, &format!("nav-{}", page.name()));
        assert_eq!(r.state.page, page);
    }
    // Back over the page body, the footer bar and the navigation bar all bubble to the window root.
    for (x, y, expected) in [
        (500., 420., Page::Library),
        (700., 815., Page::Play),
        (700., 30., Page::Home),
    ] {
        r.button_down(x, y, PointerButton::Back);
        r.button_up(x, y, PointerButton::Back);
        frame(&mut r);
        assert_eq!(r.state.page, expected, "mouse Back at {x},{y}");
    }
    // No older history: Back stays on Home and does not fall through as a normal click.
    r.button_down(500., 420., PointerButton::Back);
    r.button_up(500., 420., PointerButton::Back);
    frame(&mut r);
    assert_eq!(r.state.page, Page::Home);
    // Forward restores the exact history stack.
    for expected in [Page::Play, Page::Library, Page::Rank, Page::Rank] {
        r.button_down(500., 420., PointerButton::Forward);
        r.button_up(500., 420., PointerButton::Forward);
        frame(&mut r);
        assert_eq!(r.state.page, expected);
    }
    // Other extra buttons (middle/right) never drive history.
    r.button_down(500., 420., PointerButton::Middle);
    r.button_up(500., 420., PointerButton::Middle);
    frame(&mut r);
    assert_eq!(r.state.page, Page::Rank);
    r.secondary_down(500., 420.);
    r.secondary_up(500., 420.);
    frame(&mut r);
    assert_eq!(r.state.page, Page::Rank);
    // Mouse Back over a navigation tab only navigates history; it never activates the tab itself.
    r.button_down(700., 30., PointerButton::Back);
    r.button_up(700., 30., PointerButton::Back);
    frame(&mut r);
    assert_eq!(r.state.page, Page::Library);
    // While a dialog is open the side buttons do not navigate behind it; Esc still closes it.
    key(&mut r, Key::Function(1), Mods::default());
    assert_eq!(r.state.modal, Modal::Help);
    r.button_down(500., 420., PointerButton::Back);
    r.button_up(500., 420., PointerButton::Back);
    r.button_down(500., 420., PointerButton::Forward);
    r.button_up(500., 420., PointerButton::Forward);
    frame(&mut r);
    assert_eq!(r.state.page, Page::Library);
    assert_eq!(r.state.modal, Modal::Help);
    key(&mut r, Key::Escape, Mods::default());
    assert_eq!(r.state.modal, Modal::None);
    r.button_down(500., 420., PointerButton::Forward);
    r.button_up(500., 420., PointerButton::Forward);
    frame(&mut r);
    assert_eq!(r.state.page, Page::Rank, "history resumes after the dialog closes");
}

#[test]
fn keyboard_history_page_jumps_and_browser_keys() {
    let mut r = rt(true);
    // Ctrl+1 … Ctrl+8 jump in the navigation bar's order.
    for (i, page) in Page::ALL.iter().enumerate() {
        let digit = char::from_digit(i as u32 + 1, 10).unwrap();
        key(&mut r, Key::Command(digit), ctrl());
        assert_eq!(r.state.page, *page, "Ctrl+{digit}");
    }
    assert_eq!(r.state.page, Page::Tools);
    // Alt+Left, Backspace and the dedicated BrowserBack key walk history back.
    key(&mut r, Key::Left, Mods::ALT);
    assert_eq!(r.state.page, Page::Friends);
    key(&mut r, Key::Backspace, Mods::default());
    assert_eq!(r.state.page, Page::Rank);
    key(&mut r, Key::BrowserBack, Mods::default());
    assert_eq!(r.state.page, Page::Data);
    // Alt+Right and BrowserForward move forward again.
    key(&mut r, Key::Right, Mods::ALT);
    assert_eq!(r.state.page, Page::Rank);
    key(&mut r, Key::BrowserForward, Mods::default());
    assert_eq!(r.state.page, Page::Friends);
    // Modified Backspace/Left are not history shortcuts.
    key(&mut r, Key::Backspace, ctrl());
    key(&mut r, Key::Backspace, Mods::ALT);
    key(&mut r, Key::Left, ctrl());
    assert_eq!(r.state.page, Page::Friends);
    // History does not move behind an open dialog; Esc closes it first.
    key(&mut r, Key::Function(1), Mods::default());
    assert_eq!(r.state.modal, Modal::Help);
    key(&mut r, Key::Backspace, Mods::default());
    key(&mut r, Key::Left, Mods::ALT);
    key(&mut r, Key::BrowserBack, Mods::default());
    key(&mut r, Key::Command('1'), ctrl());
    assert_eq!(r.state.page, Page::Friends);
    assert_eq!(r.state.modal, Modal::Help);
    key(&mut r, Key::Escape, Mods::default());
    assert_eq!(r.state.modal, Modal::None);
    // Enter keeps its documented defaults: refresh on the Friends page and submit in the login dialog.
    clear_sent();
    key(&mut r, Key::Enter, Mods::default());
    assert!(sent().iter().any(|m| m == "refresh"), "{:?}", sent());
    let mut login = rt(true);
    login.update(|s, _| {
        s.modal = Modal::Login;
        s.who = TextEdit::new("炉边玩家");
        s.ticket = SecretInput::new("a".repeat(24));
    });
    frame(&mut login);
    clear_sent();
    key(&mut login, Key::Enter, Mods::default());
    assert_eq!(login.state.modal, Modal::None);
    assert!(!login.state.pending_login);
    assert!(
        sent().iter().any(|m| m.starts_with("connect\t炉边玩家\taaaa")),
        "{:?}",
        sent()
    );
    // Enter confirms a pending invitation dialog, and Esc cancels it without sending anything.
    let mut invite = rt(true);
    press(&mut invite, "nav-好友");
    press(&mut invite, "challenge");
    assert!(matches!(invite.state.modal, Modal::Challenge(..)));
    clear_sent();
    key(&mut invite, Key::Escape, Mods::default());
    assert_eq!(invite.state.modal, Modal::None);
    assert!(sent().is_empty(), "Esc must cancel the unsent invitation: {:?}", sent());
    press(&mut invite, "challenge");
    clear_sent();
    key(&mut invite, Key::Enter, Mods::default());
    assert_eq!(invite.state.modal, Modal::None);
    let invites: Vec<_> = sent().into_iter().filter(|m| m.starts_with("invite\t")).collect();
    assert_eq!(invites.len(), 1, "{invites:?}");
    assert!(
        invites[0].ends_with("\tstandard_ranked\t1\tdefault"),
        "{}",
        invites[0]
    );
}

#[test]
fn function_keys_refresh_focus_search_and_show_help() {
    let mut r = rt(true);
    // F5 on Home refreshes the online lobby lists; offline server pages explain instead of sending.
    clear_sent();
    key(&mut r, Key::Function(5), Mods::default());
    assert!(sent().iter().any(|m| m == "refresh"), "{:?}", sent());
    assert!(r.state.last_info.contains("刷新"));
    let mut offline = rt(false);
    clear_sent();
    key(&mut offline, Key::Function(5), Mods::default());
    assert!(sent().is_empty(), "offline F5 must not ask the lobby to refresh: {:?}", sent());
    assert!(offline.state.last_info.contains("登录大厅"), "{}", offline.state.last_info);
    // Ctrl+F on Home (no search box) explains instead of stealing focus.
    key(&mut r, Key::Command('f'), ctrl());
    assert!(focused(&r).is_none());
    assert!(r.state.last_info.contains("没有搜索框"), "{}", r.state.last_info);
    // Friends: Ctrl+F focuses the search input; typing and Backspace edit it instead of navigating.
    press(&mut r, "nav-好友");
    clear_sent();
    key(&mut r, Key::Command('f'), ctrl());
    assert_eq!(focused(&r).as_deref(), Some("filter"));
    r.key(KeyEvent { key: Key::Text("暮".into()), mods: Mods::default() });
    frame(&mut r);
    assert_eq!(r.state.query.text, "暮");
    key(&mut r, Key::Backspace, Mods::default());
    assert_eq!(r.state.query.text, "", "Backspace edits the focused search box");
    assert_eq!(r.state.page, Page::Friends);
    // F5 refreshes roster and summary while the search box is focused too.
    clear_sent();
    key(&mut r, Key::Function(5), Mods::default());
    assert!(sent().iter().any(|m| m == "refresh"), "{:?}", sent());
    // Library: F5 reloads the local book; Ctrl+F and F3 both focus its filter.
    press(&mut r, "nav-牌库");
    clear_sent();
    key(&mut r, Key::Function(5), Mods::default());
    assert_eq!(sent(), vec!["book".to_string()]);
    key(&mut r, Key::Command('f'), ctrl());
    assert_eq!(focused(&r).as_deref(), Some("filter"));
    press(&mut r, "nav-排行");
    key(&mut r, Key::Function(3), Mods::default());
    assert_eq!(focused(&r).as_deref(), Some("filter"));
    // Puzzles: F5 requests the list again.
    press(&mut r, "nav-谜题");
    clear_sent();
    key(&mut r, Key::Function(5), Mods::default());
    assert_eq!(sent(), vec!["puzzle\tlist".to_string()]);
    // Play: F5 refreshes the lobby state; Ctrl+F focuses the deck filter.
    press(&mut r, "nav-对战");
    clear_sent();
    key(&mut r, Key::Function(5), Mods::default());
    assert!(sent().iter().any(|m| m == "refresh"), "{:?}", sent());
    key(&mut r, Key::Command('f'), ctrl());
    assert_eq!(focused(&r).as_deref(), Some("filter"));
    // Tools has no list: F5 and search only explain.
    press(&mut r, "nav-工具");
    clear_sent();
    key(&mut r, Key::Function(5), Mods::default());
    assert!(sent().is_empty());
    assert!(r.state.last_info.contains("工具页"), "{}", r.state.last_info);
    key(&mut r, Key::Function(3), Mods::default());
    assert!(r.state.last_info.contains("没有搜索框"), "{}", r.state.last_info);
    // F1 opens the shortcut reference listing every documented shortcut; F1/Esc close it.
    key(&mut r, Key::Function(1), Mods::default());
    assert_eq!(r.state.modal, Modal::Help);
    let text = all_text(&r);
    for (label, detail) in crate::shortcuts::HELP {
        assert!(text.contains(label), "help missing shortcut label: {label}");
        assert!(text.contains(detail), "help missing shortcut detail: {detail}");
    }
    key(&mut r, Key::Function(1), Mods::default());
    assert_eq!(r.state.modal, Modal::None);
    key(&mut r, Key::Function(1), Mods::default());
    key(&mut r, Key::Escape, Mods::default());
    assert_eq!(r.state.modal, Modal::None);
    // Esc still cancels an update prompt with the existing decline command.
    r.update(|s, _| s.modal = Modal::Update);
    frame(&mut r);
    clear_sent();
    key(&mut r, Key::Escape, Mods::default());
    assert_eq!(r.state.modal, Modal::None);
    assert_eq!(sent(), vec!["confirm\tcancel".to_string()]);
}

#[test]
fn help_and_pending_panels_fit_the_minimum_window() {
    for (w, h) in [(1060., 684.), (1360., 838.)] {
        // The shortcut reference must stay inside the window at the minimum supported size.
        let mut r = rt_with(State::default(), w, h);
        key(&mut r, Key::Function(1), Mods::default());
        assert_eq!(r.state.modal, Modal::Help);
        let body = el(&r, "dialog-body").rect;
        assert!(
            body[0] >= -0.6
                && body[1] >= -0.6
                && body[0] + body[2] <= w + 0.6
                && body[1] + body[3] <= h + 0.6,
            "help dialog leaves the {w}x{h} window: {body:?}"
        );
        let text = all_text(&r);
        for (label, detail) in crate::shortcuts::HELP {
            assert!(text.contains(label) && text.contains(detail), "help missing {label}");
        }
        r.update(|s, _| s.modal = Modal::None);
        frame(&mut r);

        // Every pending state keeps its actions visible, unclipped, and inside the window.
        let cases: [(&str, bool, bool, bool, &[&str], &[&str]); 4] = [
            (
                "sent",
                false,
                false,
                false,
                &["change-deck", "decline", "pending-deck"],
                &["withdraw-invite", "view-invite"],
            ),
            (
                "received",
                true,
                false,
                false,
                &["accept", "decline", "pending-deck"],
                &["accept-invite", "decline-invite"],
            ),
            (
                "matched",
                true,
                true,
                false,
                &["accept", "decline", "pending-deck"],
                &["accept-invite", "decline-invite"],
            ),
            (
                "confirmed",
                false,
                true,
                true,
                &["decline", "pending-deck"],
                &["withdraw-invite", "view-invite"],
            ),
        ];
        for (name, incoming, assigned, self_ready, friends_keys, play_keys) in cases {
            let mut state = State::default();
            preview::sample(&mut state);
            invite_desk(&mut state, "offer-layout", incoming, assigned, self_ready);
            let mut r = rt_with(state, w, h);
            press(&mut r, "nav-好友");
            // The footer's pending-invitation shortcut must stay visible next to the other entries.
            visible_button(&r, "invite-link", w, h);
            visible_button(&r, "versions", w, h);
            for k in friends_keys {
                if *k == "pending-deck" {
                    let card = el(&r, k);
                    let rect = card.rect;
                    assert!(
                        rect[2] > 0.
                            && rect[3] > 0.
                            && rect[0] >= -0.6
                            && rect[1] >= -0.6
                            && rect[0] + rect[2] <= w + 0.6
                            && rect[1] + rect[3] <= h + 0.6,
                        "{name} pending deck card leaves {w}x{h}: {rect:?}"
                    );
                } else {
                    visible_button(&r, k, w, h);
                }
            }
            let text = all_text(&r);
            assert!(text.contains("暮色行者"), "{name} panel should name the friend");
            assert!(text.contains("元素咆哮"), "{name} panel should name the selected deck");
            assert!(text.contains("有效至"), "{name} panel should show the invitation deadline");
            press(&mut r, "nav-对战");
            let summary = el(&r, "play-summary").rect;
            for k in play_keys.iter().chain(["play-game"].iter()) {
                let button = visible_button(&r, k, w, h);
                assert!(button[1] + button[3] <= summary[1] + summary[3] - 5.,
                    "{name}: {k} must remain inside its own panel at {w}x{h}");
            }
            let text = all_text(&r);
            assert!(
                text.contains("约战等待中") || text.contains("收到约战") || text.contains("匹配成功") || text.contains("已确认"),
                "{name} play page should explain the pending state"
            );
            assert!(el(&r, "deck-invite-tip").role != "button");
        }
    }
}

#[test]
fn waiting_inviter_can_switch_decks_and_withdraw() {
    let mut r = rt(true);
    invite_desk(&mut r.state, "offer-1", false, false, false);
    frame(&mut r);
    press(&mut r, "nav-对战");
    assert!(r.find("deck-0").is_some(), "deck picker stays available while waiting");
    let text = all_text(&r);
    assert!(
        text.contains("约战等待中：点击其他套牌即可更换，对方确认时按最新套牌开局。"),
        "waiting deck hint missing"
    );
    assert!(text.contains("换这套"), "other decks should offer switching");
    assert!(text.contains("使用中"), "the pending deck should be marked as in use");
    assert!(text.contains("等待好友回应"), "summary should show the pending state");
    assert!(r.find("accept-invite").is_none(), "sender cannot accept their own invitation");
    // Switching the deck while waiting sends the same deck command; the assistant turns it into a
    // validated `revise_challenge` for the pending offer.
    clear_sent();
    press(&mut r, "deck-0");
    assert!(
        sent().iter().any(|m| m == "deck\tstandard_ranked\t0"),
        "switching deck while waiting must reach the assistant: {:?}",
        sent()
    );
    assert!(!sent().iter().any(|m| m.starts_with("invite\t") || m.starts_with("answer\t")));
    // Mode stays fixed for the pending invitation and explains how to change it.
    clear_sent();
    press(&mut r, "play-mode-0");
    assert!(
        !sent().iter().any(|m| m.starts_with("mode\t")),
        "pending invitation must not switch mode silently: {:?}",
        sent()
    );
    assert_eq!(r.state.current_game_mode, 1);
    assert!(r.state.last_info.contains("约战等待中不能更换模式"), "{}", r.state.last_info);
    assert!(r.state.last_info.contains("撤回"), "{}", r.state.last_info);
    // Withdrawing is one click in the pending summary: no second confirmation dialog.
    clear_sent();
    press(&mut r, "withdraw-invite");
    assert_eq!(r.state.modal, Modal::None);
    assert!(sent().iter().any(|m| m == "answer\toffer-1\tno"), "{:?}", sent());
    assert!(r.state.last_info.contains("撤回"), "{}", r.state.last_info);
    // The Friends page shows a dedicated waiting panel with the deck, the deadline and a switch entry.
    invite_desk(&mut r.state, "offer-1b", false, false, false);
    frame(&mut r);
    press(&mut r, "nav-好友");
    for k in ["pending-deck", "change-deck", "decline"] {
        assert!(r.find(k).is_some(), "waiting panel missing {k}");
    }
    let text = all_text(&r);
    assert!(text.contains("等待好友回应") && text.contains("已收到你的约战邀请"));
    assert!(text.contains("暮色行者") && text.contains("标准天梯") && text.contains("元素咆哮"));
    assert!(text.contains("可更换"), "deck card should advertise switching");
    assert!(text.contains("有效至 02:30"), "deadline hint missing: {text}");
    // "更换套牌" and the deck card both lead to the live deck picker, where the change is made.
    press(&mut r, "change-deck");
    assert_eq!(r.state.page, Page::Play);
    press(&mut r, "nav-好友");
    press(&mut r, "pending-deck");
    assert_eq!(r.state.page, Page::Play);
    // Withdraw is available from the Friends waiting panel too.
    press(&mut r, "nav-好友");
    clear_sent();
    press(&mut r, "decline");
    assert!(sent().iter().any(|m| m == "answer\toffer-1b\tno"), "{:?}", sent());
}

#[test]
fn incoming_invite_accepts_or_declines_in_one_click() {
    let mut r = rt(true);
    invite_desk(&mut r.state, "offer-2", true, false, false);
    frame(&mut r);
    press(&mut r, "nav-好友");
    for k in ["accept", "decline", "pending-deck"] {
        assert!(r.find(k).is_some(), "incoming panel missing {k}");
    }
    let text = all_text(&r);
    assert!(text.contains("收到好友约战") && text.contains("邀请你进行一场对战"));
    assert!(text.contains("暮色行者") && text.contains("元素咆哮"));
    assert!(text.contains("可更换"));
    // Accepting is one click: no redundant confirmation dialog, and the invitation itself is sent.
    clear_sent();
    press(&mut r, "accept");
    assert_eq!(r.state.modal, Modal::None, "accepting opens no extra dialog");
    assert!(sent().iter().any(|m| m == "answer\toffer-2\tyes"), "{:?}", sent());
    assert_eq!(sent().iter().filter(|m| m.starts_with("answer\t")).count(), 1);
    assert!(r.state.last_info.contains("接受"), "{}", r.state.last_info);
    // Declining is also one click and needs no confirmation for a friend invitation.
    clear_sent();
    press(&mut r, "decline");
    assert_eq!(r.state.modal, Modal::None);
    assert!(sent().iter().any(|m| m == "answer\toffer-2\tno"), "{:?}", sent());
    assert!(r.state.last_info.contains("拒绝"), "{}", r.state.last_info);
    // The Play page lets the recipient pick a deck and accept/decline from the summary.
    press(&mut r, "nav-对战");
    for k in ["accept-invite", "decline-invite", "deck-0", "deck-invite-tip"] {
        assert!(r.find(k).is_some(), "incoming Play page missing {k}");
    }
    let text = all_text(&r);
    assert!(text.contains("收到约战：先选好套牌，再到右侧接受约战。"));
    assert!(text.contains("收到好友约战"));
    clear_sent();
    press(&mut r, "deck-0");
    assert!(sent().iter().any(|m| m == "deck\tstandard_ranked\t0"), "{:?}", sent());
    clear_sent();
    press(&mut r, "accept-invite");
    assert!(sent().iter().any(|m| m == "answer\toffer-2\tyes"), "{:?}", sent());
    clear_sent();
    press(&mut r, "decline-invite");
    assert!(sent().iter().any(|m| m == "answer\toffer-2\tno"), "{:?}", sent());
    // Without a selected deck nothing is accepted; the player is told to pick one first.
    clear_picks(&mut r.state);
    frame(&mut r);
    clear_sent();
    press(&mut r, "accept-invite");
    assert!(
        !sent().iter().any(|m| m.starts_with("answer\t")),
        "no deck, no acceptance: {:?}",
        sent()
    );
    assert!(r.state.last_info.contains("请先选用一套牌"), "{}", r.state.last_info);
    press(&mut r, "nav-好友");
    clear_sent();
    press(&mut r, "accept");
    assert!(!sent().iter().any(|m| m.starts_with("answer\t")));
    assert!(r.state.last_info.contains("请先选用一套牌"), "{}", r.state.last_info);
}

#[test]
fn assigned_match_locks_the_deck_after_confirmation() {
    // Matched, not yet confirmed: deck can still be changed and "确认准备" is one click.
    let mut r = rt(true);
    invite_desk(&mut r.state, "match-1", true, true, false);
    frame(&mut r);
    press(&mut r, "nav-对战");
    let text = all_text(&r);
    assert!(text.contains("匹配成功 · 请确认"));
    assert!(text.contains("匹配成功：先选好套牌，再到右侧确认准备。"));
    clear_sent();
    press(&mut r, "deck-0");
    assert!(sent().iter().any(|m| m == "deck\tstandard_ranked\t0"), "{:?}", sent());
    clear_sent();
    press(&mut r, "accept-invite");
    assert!(sent().iter().any(|m| m == "answer\tmatch-1\tyes"), "{:?}", sent());
    assert!(r.state.last_info.contains("已确认"), "{}", r.state.last_info);
    press(&mut r, "nav-好友");
    assert!(r.find("accept").is_some());
    clear_sent();
    press(&mut r, "decline");
    assert!(sent().iter().any(|m| m == "answer\tmatch-1\tno"), "{:?}", sent());

    // A confirmed quick-match seat locks the deck until the match ends.
    let mut r = rt(true);
    invite_desk(&mut r.state, "match-2", false, true, true);
    frame(&mut r);
    press(&mut r, "nav-对战");
    let text = all_text(&r);
    assert!(text.contains("已确认 · 等待对方"));
    assert!(text.contains("已确认，等待对方；本局套牌已锁定。"));
    assert!(text.contains("已锁定当前套牌；对方确认后自动进入棋盘。"));
    clear_sent();
    press(&mut r, "deck-0");
    assert!(
        sent().is_empty(),
        "confirmed quick-match seat must not send deck changes: {:?}",
        sent()
    );
    assert!(r.state.last_info.contains("已锁定"), "{}", r.state.last_info);
    press(&mut r, "play-mode-2");
    assert!(!sent().iter().any(|m| m.starts_with("mode\t")));
    assert_eq!(r.state.current_game_mode, 1);
    clear_sent();
    press(&mut r, "withdraw-invite");
    assert!(sent().iter().any(|m| m == "answer\tmatch-2\tno"), "{:?}", sent());
    press(&mut r, "nav-好友");
    assert!(r.find("accept").is_none(), "confirmed seat offers no second confirmation");
    assert!(r.find("change-deck").is_none());
    clear_sent();
    press(&mut r, "pending-deck");
    assert_eq!(r.state.page, Page::Friends, "a locked deck card is not a shortcut");
    assert!(sent().is_empty());
    press(&mut r, "decline");
    assert!(sent().iter().any(|m| m == "answer\tmatch-2\tno"), "{:?}", sent());
}

#[test]
fn confirmation_dialog_shows_what_will_be_sent_and_sends_once() {
    let mut r = rt(true);
    press(&mut r, "nav-好友");
    press(&mut r, "challenge");
    assert!(matches!(r.state.modal, Modal::Challenge(..)));
    let text = all_text(&r);
    for needle in [
        "发出标准天梯约战",
        "对战模式",
        "本次套牌",
        "元素咆哮",
        "仍可更换套牌",
        "发送约战",
    ] {
        assert!(text.contains(needle), "confirmation dialog missing {needle:?}");
    }
    // The dialog's button sends the invitation exactly once and closes.
    clear_sent();
    press(&mut r, "confirm-offer");
    assert_eq!(r.state.modal, Modal::None);
    let sent_now = sent();
    assert_eq!(sent_now.len(), 1, "{sent_now:?}");
    assert!(sent_now[0].starts_with("invite\thou-") && sent_now[0].ends_with("\tstandard_ranked\t1\tdefault"));
    // Cancel closes without sending anything.
    press(&mut r, "challenge");
    clear_sent();
    press(&mut r, "cancel-offer");
    assert_eq!(r.state.modal, Modal::None);
    assert!(sent().is_empty());
    // Once the assistant publishes the pending state the panel reflects it and the deck can change.
    r.update(|s, _| invite_desk(s, "offer-3", false, false, false));
    frame(&mut r);
    assert!(r.find("change-deck").is_some() && r.find("decline").is_some());
}

#[test]
fn stage_transitions_leave_the_pending_panel_for_the_match_view() {
    // Accepting an invitation moves the session from lobby to waiting/ready; the desktop follows
    // to the match panel instead of stranding the player on the now-empty pending invitation.
    let mut s = State::default();
    preview::sample(&mut s);
    let mut tx = rune::Tx::default();
    s.jump(Page::Friends);
    invite_desk(&mut s, "offer-4", false, false, false);
    s.event("desk\t{\"stage\":\"waiting\",\"online\":true,\"mode\":\"standard_ranked\"}", &mut tx);
    assert_eq!(s.page, Page::Play);
    assert!(s.in_game());
    assert!(s.invite().is_empty());
}

#[test]
fn clock_formats_beijing_deadline() {
    assert_eq!(model::clock(0), "—");
    assert_eq!(model::clock(1_798_223_400_000), "02:30");
    assert_eq!(model::clock(0), crate::model::clock(-1));
}

#[test]
fn event_actions_are_bound_to_the_visible_stage() {
    for (w, h) in [(1060., 684.), (1360., 838.), (1700., 960.)] {
        let scene = |name: &str| {
            let mut s = State::default();
            (preview::SCENES.iter().find(|(n, _)| *n == name).unwrap().1)(&mut s);
            rt_with(s, w, h)
        };
        let mut r = scene("event-draft");
        clear_sent();
        press(&mut r, "choice-HERO_01");
        assert!(sent().is_empty());
        press(&mut r, "event-move");
        assert!(
            sent()
                .iter()
                .any(|s| s == "event\tmove\tpreview\t0\t1\t3\tHERO_01")
        );
        let mut r = scene("events");
        clear_sent();
        press(&mut r, "slot-preview-2");
        assert!(sent().contains(&"event\tjoin\tpreview\t2".to_string()));
        press(&mut r, "studio-1");
        clear_sent();
        press(&mut r, "desk-twin");
        assert_eq!(
            sent(),
            ["referee\tnew\tstandard_casual\ttwin\t30\t1\treplace"]
        );
        let mut r = scene("event-watch");
        clear_sent();
        press(&mut r, "replay-back");
        assert!(sent().contains(&"watch\tpreview\t4\t0".to_string()));
        press(&mut r, "watch-end");
        assert!(sent().contains(&"watch\tpreview\t-1\t0".to_string()));
    }
}
