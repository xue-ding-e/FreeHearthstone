use super::*;
use model::{clear_sent, flag, send, sent, txt};
use rune::{Env, Runtime, SecretInput, TextEdit};

#[test]
fn distribution_and_access_are_user_choices() {
    for (w, h) in [(1060., 684.), (1360., 838.)] {
        let mut r = rt(false, w, h);
        press(&mut r, "footer-server");
        assert_eq!(r.state.modal, Modal::Connection);
        for mode in ["host", "join", "offline", "gateway"] {
            press(&mut r, &format!("kind-{mode}"));
            assert_eq!(r.state.settings.choice, mode);
            assert_eq!(r.state.settings.kind, "offline");
        }
        press(&mut r, "site-cancel");
        press(&mut r, "versions");
        assert_eq!(r.state.modal, Modal::Release);
        r.update(|s, tx| {
            s.event(
                "release\t0.9.0-preview.12\t0.9.0-preview.13\t有更新\t1\t-1\t1\t0",
                tx,
            )
        });
        frame(&mut r);
        assert!(r.find("get-cnb").is_some() && r.find("get-github").is_some());
        press(&mut r, "dismiss");
        press(&mut r, "nav-工具");
        press(&mut r, "toggle-automation");
        assert_eq!(r.state.modal, Modal::Automation);
        press(&mut r, "ai-cancel");
        assert!(!r.state.settings.automation);
        press(&mut r, "nav-谜题");
        r.update(|s, _| crate::puzzles::event(s, "puzzle-view", include_str!("qa-puzzle.json")));
        frame(&mut r);
        assert!(r.find("action-1").is_some() && r.find("puzzle-copy").is_some());
        press(&mut r, "edit-puzzle");
        assert_eq!(r.state.modal, Modal::PuzzleEdit);
        press(&mut r, "edit-two");
        assert!(r.find("edit-add").is_some());
        press(&mut r, "dismiss");
    }
}

#[test]
fn released_invites_and_live_update_prompts_do_not_interfere() {
    let mut s = State::default();
    let mut tx = Tx::default();
    s.event("connection\tjoin\t192.168.1.8:17890\t直连\t0\t\t", &mut tx);
    s.event("game\tready", &mut tx);
    s.event("login\t{}", &mut tx);
    s.event(
        "release\t0.9.0-preview.12\t0.9.0-preview.13\t有更新\t1\t-1\t1\t0",
        &mut tx,
    );
    assert_eq!(s.modal, Modal::Login);
    s.who = TextEdit::new("玩家");
    s.ticket = SecretInput::new("a".repeat(24));
    s.login();
    assert!(s.pending_login);
    s.ticket = SecretInput::new(format!("FH1.{}", "a".repeat(196)));
    s.login();
    assert!(s.ticket.is_empty() && !s.pending_login);
    assert_eq!(sent().last().unwrap().split('\t').count(), 3, "direct invite must keep the helper protocol");
    s.event("peer-ready\t1", &mut tx);
    s.event("offline\tclosed", &mut tx);
    assert!(!s.settings.guest_ready && !s.live);
}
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
fn rt(online: bool, w: f32, h: f32) -> Runtime<State> {
    let mut state = State::default();
    if online {
        preview::sample(&mut state)
    }
    rt_with(state, w, h)
}
fn rt_with(state: State, w: f32, h: f32) -> Runtime<State> {
    let mut rt = Runtime::new(
        state,
        ui::view,
        (w, h),
        Env {
            system_dark: true,
            scale: 1.,
        },
    );
    frame(&mut rt);
    rt
}
/// Default first run: gateway preset saved, original folder chosen, no independent copy yet.
fn first_run_state() -> State {
    let mut s = State::default();
    s.settings.version = "0.9.0-preview.13".into();
    crate::settings::event(
        &mut s,
        &[
            "connection",
            "gateway",
            "hub.example",
            "hub.example",
            "0",
            "hub.example",
            "",
        ],
    );
    s.ready = true;
    s.installed = false;
    s.source = r"C:\Program Files (x86)\Hearthstone".into();
    s.copy_root = r"C:\ProgramData\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods".into();
    s.copy_custom = false;
    s.free = 87;
    s.session_log = "FreeHearthstone-20261225-000000-0000000000.txt".into();
    s
}
fn scene(name: &str, s: &mut State) {
    let f = preview::SCENES
        .iter()
        .find(|(n, _)| *n == name)
        .unwrap_or_else(|| panic!("missing preview scene: {name}"))
        .1;
    f(s);
}
fn el(rt: &Runtime<State>, key: &str) -> rune::ElementInfo {
    rt.elements()
        .into_iter()
        .find(|e| e.key.as_deref() == Some(key))
        .unwrap_or_else(|| panic!("not displayed: {key}"))
}
fn texts_within(rt: &Runtime<State>, key: &str) -> Vec<rune::ElementInfo> {
    let root = el(rt, key);
    let prefix = format!("{}/", root.path);
    rt.elements()
        .into_iter()
        .filter(|e| {
            e.text.is_some() && (e.path == root.path || e.path.starts_with(&prefix))
        })
        .collect()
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
        r[2] > 0. && r[3] > 0. && r[0] >= -0.6 && r[1] >= -0.6 && r[0] + r[2] <= w + 0.6 && r[1] + r[3] <= h + 0.6,
        "{key} leaves the {w}x{h} window: {r:?}"
    );
    assert!(
        (e.target[2] - r[2]).abs() < 0.6 && (e.target[3] - r[3]).abs() < 0.6,
        "{key} is clipped at {w}x{h}: rect {r:?}, visible {:?}",
        e.target
    );
    r
}
/// Every listed text run must sit inside the keyed box and stay unclipped.
fn texts_fit(rt: &Runtime<State>, key: &str, needles: &[&str]) {
    let outer = el(rt, key).rect;
    let inside = texts_within(rt, key);
    for needle in needles {
        let t = inside
            .iter()
            .find(|e| e.text.as_deref().is_some_and(|s| s.contains(needle)))
            .unwrap_or_else(|| panic!("text {needle:?} not rendered inside {key}"));
        assert!(
            t.rect[0] >= outer[0] - 0.6
                && t.rect[0] + t.rect[2] <= outer[0] + outer[2] + 0.6
                && t.rect[1] >= outer[1] - 0.6
                && t.rect[1] + t.rect[3] <= outer[1] + outer[3] + 0.6,
            "text {needle:?} escapes {key}: {:?} not inside {outer:?}",
            t.rect
        );
        assert!(
            (t.target[2] - t.rect[2]).abs() < 0.6 && (t.target[3] - t.rect[3]).abs() < 0.7,
            "text {needle:?} is clipped inside {key}: rect {:?}, visible {:?}",
            t.rect,
            t.target
        );
    }
}
fn box_inside(inner: [f32; 4], outer: [f32; 4]) -> bool {
    inner[0] >= outer[0] - 0.6
        && inner[1] >= outer[1] - 0.6
        && inner[0] + inner[2] <= outer[0] + outer[2] + 0.6
        && inner[1] + inner[3] <= outer[1] + outer[3] + 0.6
}
#[test]
fn custom_rules_keep_quick_match_out_of_the_selected_invitation() {
    for (w, h) in [(1060., 684.), (1360., 838.)] {
        let mut r = rt(true, w, h);
        r.update(|s, _| {
            (preview::SCENES
                .iter()
                .find(|(name, _)| *name == "rules")
                .unwrap()
                .1)(s)
        });
        frame(&mut r);
        assert!(r.find("swap-rule").is_some());
        assert!(r.find("queue-start").is_none());
        assert!(r.find("default-rule").is_some());
        press(&mut r, "select-rival");
        assert_eq!(r.state.page, Page::Friends);
    }
}
#[test]
fn player_navigation_and_selection() {
    for size in [(1060., 684.), (1360., 838.), (1700., 960.)] {
        let mut rt = rt(true, size.0, size.1);
        press(&mut rt, "nav-排行");
        assert_eq!(rt.state.page, Page::Rank);
        press(&mut rt, "podium-1");
        assert_eq!(rt.state.modal, Modal::Profile(1));
        press(&mut rt, "dismiss");
        assert_eq!(rt.state.modal, Modal::None);
        press(&mut rt, "rank-mode-2");
        assert_eq!(rt.state.mode, 2);
        press(&mut rt, "sort-1");
        assert_eq!(rt.state.score_sort, 1);
        press(&mut rt, "season");
        assert!(rt.state.season_menu);
        press(&mut rt, "season-all");
        assert!(!rt.state.season_menu);
        press(&mut rt, "nav-数据");
        press(&mut rt, "history-0");
        assert_eq!(rt.state.modal, Modal::History(0));
        press(&mut rt, "detail-close-body");
        press(&mut rt, "nav-对战");
        press(&mut rt, "select-rival");
        assert_eq!(rt.state.page, Page::Friends);
        press(&mut rt, "favorites");
        assert!(rt.state.fav_only);
        press(&mut rt, "challenge");
        assert!(matches!(rt.state.modal, Modal::Challenge(..)));
        press(&mut rt, "cancel-offer");
        press(&mut rt, "nav-工具");
        assert_eq!(rt.state.page, Page::Tools);
        press(&mut rt, "back");
        assert_eq!(rt.state.page, Page::Friends);
        press(&mut rt, "forward");
        assert_eq!(rt.state.page, Page::Tools);
    }
}
#[test]
fn offline_preflight_and_confirm_do_not_activate_game() {
    let mut r = rt(false, 1060., 684.);
    r.update(|s, _| s.ready = true);
    frame(&mut r);
    press(&mut r, "launch");
    assert_eq!(r.state.page, Page::Tools);
    assert!(!r.state.busy);
    r.update(|s, tx| s.event("config\t1\t\t42\tsession\t0\t0", tx));
    frame(&mut r);
    press(&mut r, "check");
    assert!(r.state.busy);
    r.update(|s, tx| s.event("failure\tB223\t测试失败", tx));
    assert_eq!(r.state.code, "B223");
    assert!(!r.state.live);
    r.update(|s, tx| s.event("confirm\t更新", tx));
    frame(&mut r);
    assert!(!r.state.can_keep_components);
    press(&mut r, "update-cancel");
    r.update(|s, tx| s.event("confirm\t可保留旧插件\t1", tx));
    frame(&mut r);
    assert!(r.state.can_keep_components);
    model::clear_sent();
    press(&mut r, "update-no");
    assert_eq!(model::sent(), vec!["confirm\tno"]);
    assert_eq!(r.state.modal, Modal::None);
}
#[test]
fn interrupted_session_late_events_and_credentials() {
    let mut s = State::default();
    let mut tx = Tx::default();
    s.event("game\t就绪", &mut tx);
    s.event("login\t{}", &mut tx);
    s.login();
    assert!(s.pending_login);
    assert_eq!(s.modal, Modal::Login);
    s.who = TextEdit::new("样例");
    s.ticket = SecretInput::new("short");
    s.login();
    assert!(s.pending_login);
    s.ticket = SecretInput::new("f".repeat(24));
    s.login();
    assert!(!s.pending_login);
    assert!(s.ticket.is_empty());
    s.event(
        "desk\t{\"online\":true,\"stage\":\"lobby\",\"mode\":\"wild_ranked\"}",
        &mut tx,
    );
    assert!(s.online());
    assert_eq!(s.current_game_mode, 2);
    s.event(
        "desk\t{\"online\":true,\"stage\":\"finished\",\"outcome\":-1}",
        &mut tx,
    );
    assert!(s.in_game());
    assert_eq!(s.page, Page::Play);
    s.event("desk\t{\"online\":true,\"stage\":\"lobby\"}", &mut tx);
    assert_eq!(s.page, Page::Friends);
    s.event("offline\t游戏退出", &mut tx);
    assert!(!s.online() && !s.live && !s.local_game);
    assert!(s.current_pick().is_none());
    assert!(s.ticket.is_empty());
    send("test\nwithout transport");
}
#[test]
fn incoming_invitation_target_and_modal_are_single_match_scoped() {
    let mut s = State::default();
    preview::sample(&mut s);
    let mut tx = Tx::default();
    s.event(
        "desk\t{\"stage\":\"lobby\",\"invite\":\"one\",\"incoming\":true}",
        &mut tx,
    );
    assert_eq!(s.page, Page::Friends);
    assert!(flag(&s.desk, "incoming"));
    s.modal = Modal::Answer("one".into(), true);
    s.event(
        "desk\t{\"stage\":\"lobby\",\"invite\":\"two\",\"incoming\":true}",
        &mut tx,
    );
    assert_eq!(s.modal, Modal::None);
    assert_eq!(txt(&s.desk, "invite"), "two");
}
#[test]
fn filters_keep_private_history_out_of_public_details() {
    let mut s = State::default();
    preview::sample(&mut s);
    assert_eq!(s.ranks().count(), 16);
    assert_eq!(model::rate(s.personal("wild_ranked").unwrap()), "75.6%");
    assert_eq!(model::when(0), "01-01   08:00");
    assert_eq!(model::when(-1), "—");
}

#[test]
fn local_library_is_account_scoped_and_does_not_echo_raw_codes() {
    let mut r = rt(false, 1060., 684.);
    press(&mut r, "nav-牌库");
    assert_eq!(r.state.page, Page::Library);
    assert!(r.state.book.rows.is_empty());
    let id = "e".repeat(64);
    r.update(|s, tx| {
        s.event("book-begin\tblack-empire", tx);
        s.event(&format!("book-row\t{id}\t样例牌\t德鲁伊\t1\t40\t6\t29"), tx);
        s.event("book-end\t1", tx);
        s.event("book-detail\told\t错局内容", tx);
        s.event(
            &format!("book-detail\t{id}\t2 × 卡名|备选 · 持有者|1 × 模块"),
            tx,
        );
    });
    frame(&mut r);
    assert_eq!(r.state.book.items.len(), 3);
    assert_eq!(r.state.book.rows[0].side, 6);
    press(&mut r, "rename");
    assert!(matches!(r.state.modal, Modal::RenameDeck(_)));
    press(&mut r, "cancel-book");
    press(&mut r, "book-archive");
    assert!(matches!(r.state.modal, Modal::ArchiveDeck(_)));
    press(&mut r, "cancel-book");
    press(&mut r, "book-local");
    assert_eq!(r.state.modal, Modal::ReadProfiles);
}

#[test]
fn local_backup_selection_and_archive_preview_are_explicit() {
    for (w, h) in [(1060., 684.), (1360., 838.)] {
        let mut r = rt(false, w, h);
        press(&mut r, "nav-工具");
        press(&mut r, "local-data");
        assert_eq!(r.state.modal, Modal::Backup);
        assert!(r.state.backup.busy);
        r.update(|s, tx| {
            for (key, files, bytes) in [
                ("platform", "1", "243"),
                ("saves", "18", "2412544"),
                ("decks", "6", "13208"),
                ("host-rules", "1", "162"),
                ("match-notes", "4", "512"),
                ("match-decks", "2", "1840"),
                ("receipts", "3", "4096"),
            ] {
                s.event(&format!("backup-item\t{key}\t{files}\t{bytes}"), tx);
            }
            s.event("backup-scan-done\t35", tx);
        });
        frame(&mut r);
        assert!(!r.state.backup.busy);
        assert_eq!(
            r.state
                .backup
                .items
                .iter()
                .filter(|item| item.selected)
                .count(),
            7
        );
        assert!(r.find("backup-export").is_some() && r.find("backup-import-open").is_some());
        press(&mut r, "backup-row-platform");
        assert!(!r.state.backup.items[0].selected);
        press(&mut r, "backup-export");
        assert!(r.state.backup.busy);
        r.update(|s, tx| {
            s.event(
                "backup-result\tok\t已导出 6 项（2.4 MiB）：FreeHearthstone-Backup-测试.fhb。",
                tx,
            )
        });
        frame(&mut r);
        assert!(
            !r.state.backup.busy
                && r.state.backup.message.contains("已导出")
                && !r.state.backup.error
        );
        press(&mut r, "backup-import-open");
        assert!(r.state.backup.busy);
        r.update(|s, tx| {
            s.event(
                "backup-preview-begin\tFreeHearthstone-Backup-20261225-213000.fhb\t2026-12-25 21:30\t3\t2426157",
                tx,
            );
            s.event("backup-archive-item\tplatform\t1\t243", tx);
            s.event("backup-archive-item\tdecks\t6\t13208", tx);
            s.event("backup-archive-item\thost-rules\t1\t162", tx);
            s.event("backup-preview-done", tx);
        });
        frame(&mut r);
        assert!(r.state.backup.preview && !r.state.backup.busy);
        assert_eq!(r.state.backup.archive_items.len(), 3);
        assert!(r.state
            .backup
            .items
            .iter()
            .all(|item| item.selected == (item.key != "platform")));
        assert!(r.state.backup.archive_items.iter().all(|item| item.selected));
        press(&mut r, "backup-row-host-rules");
        assert!(r.state
            .backup
            .archive_items
            .iter()
            .any(|item| item.key == "host-rules" && !item.selected));
        assert_eq!(r.state.backup.selected_csv(), "platform,decks");
        assert!(r.find("backup-import-apply").is_some() && r.find("backup-export").is_none());
        press(&mut r, "backup-import-apply");
        assert!(r.state.backup.busy);
        r.update(|s, tx| {
            for (key, files, bytes) in [
                ("platform", "1", "243"),
                ("saves", "0", "0"),
                ("decks", "6", "13208"),
                ("host-rules", "1", "162"),
                ("match-notes", "0", "0"),
                ("match-decks", "0", "0"),
                ("receipts", "0", "0"),
            ] {
                s.event(&format!("backup-item\t{key}\t{files}\t{bytes}"), tx);
            }
            s.event("backup-scan-done\t8", tx);
            s.event(
                "backup-result\tok\t已恢复 2 项，共 7 个文件。导入前的数据已自动备份到 Backups 目录。",
                tx,
            );
        });
        frame(&mut r);
        assert!(!r.state.backup.preview && !r.state.backup.busy && !r.state.backup.error);
        let platform = r.state.backup.items.iter().find(|item| item.key == "platform").unwrap();
        let saves = r.state.backup.items.iter().find(|item| item.key == "saves").unwrap();
        assert!(platform.available && platform.selected);
        assert!(!saves.available && !saves.selected);
        // A failed apply stays in the preview for retry or explicit cancellation.
        press(&mut r, "backup-import-open");
        r.update(|s, tx| {
            s.event("backup-preview-begin\tbad.fhb\t2026-12-25 21:31\t1\t10", tx);
            s.event("backup-archive-item\tplatform\t1\t10", tx);
            s.event("backup-preview-done", tx);
        });
        frame(&mut r);
        r.update(|s, tx| s.event("backup-result\terror\t校验失败，未执行导入。", tx));
        frame(&mut r);
        assert!(r.state.backup.preview && r.state.backup.error && r.find("backup-import-apply").is_some());
        press(&mut r, "backup-import-cancel");
        assert!(!r.state.backup.preview);
        assert_eq!(r.state.backup.items.iter().filter(|item| item.selected).count(), 3);
        press(&mut r, "dismiss");
        assert_eq!(r.state.modal, Modal::None);
    }
}

#[test]
fn local_backup_is_read_only_while_a_game_is_running() {
    let mut r = rt(true, 1060., 684.);
    press(&mut r, "nav-工具");
    press(&mut r, "local-data");
    assert_eq!(r.state.modal, Modal::Backup);
    r.update(|s, tx| {
        s.event("backup-item\tplatform\t1\t243", tx);
        s.event("backup-scan-done\t1", tx);
    });
    frame(&mut r);
    assert!(r.state.backup.items[0].available && r.state.backup.items[0].selected);
    assert!(r.find("backup-export").is_some() && r.find("backup-import-open").is_some());
    press(&mut r, "backup-export");
    assert!(!r.state.backup.busy);
    assert!(r.state.backup.error && r.state.backup.message.contains("退出游戏"));
    frame(&mut r);
    assert!(r.find("backup-import-open").is_some());
    press(&mut r, "backup-import-open");
    assert!(!r.state.backup.busy);
    assert!(r.state.backup.error && r.state.backup.message.contains("退出游戏"));
    press(&mut r, "dismiss");
    assert_eq!(r.state.modal, Modal::None);
}

#[test]
fn home_play_styles_offer_all_four_ways_and_switch_through_the_launcher() {
    for (w, h) in [(1060., 684.), (1360., 838.), (1700., 960.)] {
        clear_sent();
        let mut r = rt_with(first_run_state(), w, h);
        let page = el(&r, "page-首页").rect;
        let strip = el(&r, "playstyle").rect;
        assert!(box_inside(strip, page), "playstyle strip leaves home at {w}x{h}: {strip:?}");
        let mut rects = Vec::new();
        for key in [
            "playstyle-gateway",
            "playstyle-offline",
            "playstyle-host",
            "playstyle-join",
        ] {
            let b = visible_button(&r, key, w, h);
            assert!(box_inside(b, strip), "{key} escapes the playstyle strip at {w}x{h}: {b:?}");
            rects.push(b);
        }
        for i in 0..rects.len() {
            for j in i + 1..rects.len() {
                let (a, b) = (rects[i], rects[j]);
                assert!(
                    a[0] + a[2] <= b[0] + 0.6 || b[0] + b[2] <= a[0] + 0.6,
                    "play-style cards overlap at {w}x{h}: {a:?} vs {b:?}"
                );
            }
        }
        // Each card carries its own title and one-line explanation; the offline card stays
        // readable even while a gateway is the current mode.
        texts_fit(&r, "playstyle-gateway", &["对战服联机", "服务器 · hub.example"]);
        texts_fit(&r, "playstyle-offline", &["离线游玩", "不连服务器 · 本机收藏与存档"]);
        texts_fit(&r, "playstyle-host", &["做主机直连", "与好友直连 · 无需对战服"]);
        texts_fit(&r, "playstyle-join", &["加入主机", "填写好友地址和端口加入"]);
        let text = all_text(&r);
        assert!(text.contains("点选切换 · 离线可玩"), "gateway home must advertise offline play at {w}x{h}");
        assert!(text.contains("联机或离线均可"), "hero must say both ways work at {w}x{h}");
        for key in ["home-recent", "home-friends"] {
            let b = el(&r, key).rect;
            assert!(box_inside(b, page), "{key} leaves the home page at {w}x{h}: {b:?}");
        }
        let mut marked = Vec::new();
        for key in ["playstyle-gateway", "playstyle-offline", "playstyle-host", "playstyle-join"] {
            if texts_within(&r, key).iter().any(|e| e.text.as_deref() == Some("当前")) {
                marked.push(key);
            }
        }
        assert_eq!(marked, vec!["playstyle-gateway"], "current badge at {w}x{h}");

        // Editing the current gateway opens the dialog and sends nothing by itself.
        clear_sent();
        press(&mut r, "playstyle-gateway");
        assert_eq!(r.state.modal, Modal::Connection);
        assert_eq!(r.state.settings.choice, "gateway");
        assert!(sent().is_empty(), "editing the current gateway sent {:?}", sent());
        press(&mut r, "site-cancel");
        assert_eq!(r.state.modal, Modal::None);
        // host / join open the dialog on their own tab; the player still confirms the address.
        for mode in ["host", "join"] {
            clear_sent();
            press(&mut r, &format!("playstyle-{mode}"));
            assert_eq!(r.state.modal, Modal::Connection, "{mode} dialog");
            assert_eq!(r.state.settings.choice, mode);
            assert_eq!(r.state.settings.kind, "gateway", "opening {mode} must not save it");
            assert!(r.state.settings.entry.text.is_empty());
            assert!(sent().is_empty());
            press(&mut r, "site-cancel");
        }
        // Offline saves through the launcher: the click sends the protocol line and the state
        // follows the connection/connection-saved answer.
        clear_sent();
        press(&mut r, "playstyle-offline");
        assert_eq!(sent(), vec!["connection\toffline\t\t".to_string()]);
        assert_eq!(
            r.state.settings.kind, "gateway",
            "the UI must not pretend before the launcher answers"
        );
        r.update(|s, tx| {
            crate::settings::event(s, &["connection", "offline", "", "离线", "0", "hub.example", ""]);
            s.event("connection-saved\t离线", tx);
        });
        frame(&mut r);
        assert_eq!(r.state.settings.kind, "offline");
        assert_eq!(r.state.settings.label, "离线");
        assert!(r.state.last_info.contains("连接方式已保存"), "toast: {}", r.state.last_info);
        let text = all_text(&r);
        assert!(text.contains("离线游玩"));
        assert!(
            text.contains("不连服务器，使用本机收藏与存档"),
            "offline hero detail at {w}x{h}"
        );
        assert!(
            text.contains("离线游玩中"),
            "friends empty state should mention offline at {w}x{h}"
        );
        assert!(r.find("playstyle-offline").is_some());
        let mut marked = Vec::new();
        for key in ["playstyle-gateway", "playstyle-offline", "playstyle-host", "playstyle-join"] {
            if texts_within(&r, key).iter().any(|e| e.text.as_deref() == Some("当前")) {
                marked.push(key);
            }
        }
        assert_eq!(marked, vec!["playstyle-offline"], "offline badge at {w}x{h}");
        texts_fit(&r, "playstyle-offline", &["离线游玩", "不连服务器 · 本机收藏与存档"]);
        // Clicking the already-current offline mode is a light notice, not a second save.
        clear_sent();
        press(&mut r, "playstyle-offline");
        assert!(sent().is_empty());
        assert!(r.state.last_info.contains("当前已是离线游玩"));
        // From offline, the gateway shortcut saves the first preset and nothing else.
        clear_sent();
        press(&mut r, "playstyle-gateway");
        assert_eq!(sent(), vec!["connection\tgateway\thub.example\t".to_string()]);
        assert_eq!(r.state.settings.kind, "offline");
        r.update(|s, tx| {
            crate::settings::event(
                s,
                &["connection", "gateway", "hub.example", "hub.example", "0", "hub.example", ""],
            );
            s.event("connection-saved\thub.example", tx);
        });
        frame(&mut r);
        assert_eq!(r.state.settings.kind, "gateway");
        // A rejected switch leaves the saved mode untouched and surfaces the launcher's reason.
        clear_sent();
        press(&mut r, "playstyle-offline");
        assert_eq!(sent(), vec!["connection\toffline\t\t".to_string()]);
        r.update(|s, tx| {
            s.event("connection-error\t游戏运行期间不能切换连接。请先正常退出游戏。", tx)
        });
        frame(&mut r);
        assert_eq!(r.state.settings.kind, "gateway");
        assert!(r.state.settings.error.contains("游戏运行期间不能切换连接"));
        assert!(r.state.last_info.contains("游戏运行期间不能切换连接"));
        assert!(all_text(&r).contains("游戏运行期间不能切换连接"));
    }

    // With no preset, the gateway card opens the dialog on the gateway tab instead of saving an
    // empty address.
    let mut state = first_run_state();
    state.settings.kind = "offline".into();
    state.settings.label = "离线".into();
    state.settings.address.clear();
    state.settings.presets.clear();
    let mut r = rt_with(state, 1060., 684.);
    clear_sent();
    press(&mut r, "playstyle-gateway");
    assert_eq!(r.state.modal, Modal::Connection);
    assert_eq!(r.state.settings.choice, "gateway");
    assert!(sent().is_empty());
    press(&mut r, "site-cancel");

    // Host saved: the host card reopens the dialog prefilled with the saved address for editing.
    let mut state = first_run_state();
    state.settings.kind = "host".into();
    state.settings.address = "192.0.2.8:17890".into();
    state.settings.label = "我是主机 · 192.0.2.8:17890".into();
    let mut r = rt_with(state, 1060., 684.);
    clear_sent();
    press(&mut r, "playstyle-host");
    assert_eq!(r.state.modal, Modal::Connection);
    assert_eq!(r.state.settings.choice, "host");
    assert_eq!(r.state.settings.entry.text, "192.0.2.8:17890");
    assert!(sent().is_empty());
}

#[test]
fn home_play_styles_are_locked_while_the_game_runs_or_prepares() {
    // Running game: every card still renders and answers a click, but only with the lock hint.
    let mut state = first_run_state();
    state.installed = true;
    state.live = true;
    let mut r = rt_with(state, 1060., 684.);
    let text = all_text(&r);
    assert!(text.contains("运行中 · 退出后可切换"));
    assert!(!text.contains("点选切换 · 离线可玩"));
    for key in [
        "playstyle-gateway",
        "playstyle-offline",
        "playstyle-host",
        "playstyle-join",
    ] {
        visible_button(&r, key, 1060., 684.);
        clear_sent();
        press(&mut r, key);
        assert!(sent().is_empty(), "{key} sent while live: {:?}", sent());
        assert_eq!(r.state.modal, Modal::None, "{key} opened a dialog while live");
        assert_eq!(r.state.settings.kind, "gateway");
        assert!(
            r.state.last_info.contains("退出游戏"),
            "lock hint for {key}: {}",
            r.state.last_info
        );
    }
    // Preparing: the shortcut itself refuses to act, and the strip says so behind the progress
    // dialog.
    let mut s = first_run_state();
    s.busy = true;
    clear_sent();
    for mode in ["offline", "gateway", "host", "join"] {
        crate::settings::pick_mode(&mut s, mode);
        assert!(sent().is_empty(), "{mode} sent while busy: {:?}", sent());
        assert_eq!(s.modal, Modal::None);
        assert_eq!(s.settings.kind, "gateway");
        assert!(s.last_info.contains("完成或取消"), "busy hint: {}", s.last_info);
    }
    let r = rt_with(s, 1060., 684.);
    assert!(all_text(&r).contains("准备中 · 暂不能切换"));
}

#[test]
fn first_prepare_explains_the_copy_and_updates_location_before_start() {
    for (w, h) in [(1060., 684.), (1360., 838.)] {
        clear_sent();
        let mut r = rt_with(first_run_state(), w, h);
        // Pressing the home primary action opens the preparation dialog, not a copy.
        press(&mut r, "launch");
        assert_eq!(r.state.modal, Modal::Prepare);
        assert!(!r.state.busy);
        assert!(!r.state.live);
        assert!(sent().is_empty(), "opening prepare must not send start: {:?}", sent());
        assert_eq!(r.state.page, Page::Home);
        let dialog = el(&r, "dialog-body").rect;
        assert!(dialog[2] > 0. && dialog[3] > 0., "prepare dialog did not render at {w}x{h}");
        assert!(box_inside(dialog, [0., 0., w, h]), "prepare dialog clipped at {w}x{h}: {dialog:?}");
        for needle in [
            "准备独立游戏副本",
            "约 13 GB",
            "逐文件复制并校验哈希",
            "原版游戏只读",
            "不会被改动或备份",
            "存档单独保存",
            "完成后自动进入游戏",
            "原版游戏目录",
            r"C:\Program Files (x86)\Hearthstone",
            "独立副本位置",
            r"C:\ProgramData\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods",
            "副本盘可用空间",
            "87 GiB",
            "15 GiB",
            "空间不足或想放到其他盘时可点「更改位置…」",
            "本地 NTFS 磁盘上的纯英文路径",
            "默认位置",
        ] {
            texts_fit(&r, "dialog-body", &[needle]);
        }
        for key in [
            "prepare-folder",
            "prepare-exe",
            "prepare-location",
            "prepare-start",
            "prepare-cancel",
        ] {
            let b = visible_button(&r, key, w, h);
            assert!(box_inside(b, dialog), "{key} escapes the prepare dialog at {w}x{h}: {b:?}");
        }
        assert!(r.find("prepare-reset").is_none(), "default location has no reset action");
        // Folder pickers reuse the existing commands and keep the dialog open.
        clear_sent();
        press(&mut r, "prepare-folder");
        press(&mut r, "prepare-exe");
        assert_eq!(sent(), vec!["folder".to_string(), "browse".to_string()]);
        assert_eq!(r.state.modal, Modal::Prepare);
        // Changing the location sends copy-location; the launcher's config/info events update
        // the paths and space in place while the dialog stays open.
        clear_sent();
        press(&mut r, "prepare-location");
        assert_eq!(sent(), vec!["copy-location".to_string()]);
        assert_eq!(r.state.modal, Modal::Prepare);
        r.update(|s, tx| {
            s.event(
                "config\t0\tC:\\Program Files (x86)\\Hearthstone\t156\tsession.log\t0\t0\tD:\\FreeHearthstone\\GameCopy\t1",
                tx,
            );
            s.event("info\t已更新副本位置：D:\\FreeHearthstone\\GameCopy。", tx);
        });
        frame(&mut r);
        assert_eq!(r.state.copy_root, r"D:\FreeHearthstone\GameCopy");
        assert!(r.state.copy_custom);
        assert_eq!(r.state.free, 156);
        assert_eq!(r.state.modal, Modal::Prepare);
        let dialog = el(&r, "dialog-body").rect;
        assert!(box_inside(dialog, [0., 0., w, h]), "prepare dialog clipped after info at {w}x{h}: {dialog:?}");
        for needle in [
            r"D:\FreeHearthstone\GameCopy",
            "自定义位置",
            "156 GiB",
            "已更新副本位置",
            "本机提示",
        ] {
            texts_fit(&r, "dialog-body", &[needle]);
        }
        let reset = visible_button(&r, "prepare-reset", w, h);
        assert!(box_inside(reset, dialog), "prepare-reset escapes the dialog at {w}x{h}");
        clear_sent();
        press(&mut r, "prepare-reset");
        assert_eq!(sent(), vec!["copy-location-reset".to_string()]);
        assert_eq!(r.state.modal, Modal::Prepare);
        // A rejection is only an info event: paths stay as they were and the reason is shown
        // inside the dialog instead of being swallowed by the toast.
        r.update(|s, tx| s.event("info\t不能选择网络共享或非 NTFS 路径。", tx));
        frame(&mut r);
        assert!(r.state.copy_custom);
        assert_eq!(r.state.copy_root, r"D:\FreeHearthstone\GameCopy");
        texts_fit(&r, "dialog-body", &["不能选择网络共享或非 NTFS 路径。"]);
        // A long success message from the launcher wraps inside the dialog and keeps it on screen.
        r.update(|s, tx| {
            s.event(
                "info\t副本位置已设为 D:\\FreeHearthstone\\GameCopy。点击开始准备后才会复制并校验，原版游戏不会被改动或备份。",
                tx,
            )
        });
        frame(&mut r);
        let dialog = el(&r, "dialog-body").rect;
        assert!(
            box_inside(dialog, [0., 0., w, h]),
            "prepare dialog clipped with launcher info at {w}x{h}: {dialog:?}"
        );
        texts_fit(
            &r,
            "dialog-body",
            &[
                "本机提示",
                "副本位置已设为",
                "点击开始准备后才会复制并校验",
                "原版游戏不会被改动或备份",
            ],
        );
        for key in ["prepare-reset", "prepare-start", "prepare-cancel"] {
            let b = visible_button(&r, key, w, h);
            assert!(box_inside(b, dialog), "{key} escapes the dialog with info at {w}x{h}");
        }
        // Start: the dialog closes first, then busy + start; the progress dialog takes over.
        clear_sent();
        press(&mut r, "prepare-start");
        assert_eq!(r.state.modal, Modal::None);
        assert!(r.state.busy);
        assert_eq!(r.state.phase, "正在准备游戏");
        assert_eq!(sent(), vec!["start".to_string()]);
        assert!(r.find("dialog-body").is_some());
        assert!(r.find("prepare-start").is_none());
        assert!(all_text(&r).contains("正在准备游戏"));
        // idle ends the operation without claiming the copy exists.
        r.update(|s, tx| s.event("idle\t0", tx));
        frame(&mut r);
        assert!(!r.state.busy && !r.state.installed);
        assert_eq!(r.state.modal, Modal::None);
        assert!(r.find("dialog-body").is_none());
        // A second attempt whose start fails lands on Tools with the failure code.
        press(&mut r, "launch");
        assert_eq!(r.state.modal, Modal::Prepare);
        clear_sent();
        press(&mut r, "prepare-start");
        assert!(r.state.busy);
        assert_eq!(sent(), vec!["start".to_string()]);
        r.update(|s, tx| s.event("failure\tB223\t磁盘空间不足", tx));
        frame(&mut r);
        assert!(!r.state.busy);
        assert_eq!(r.state.code, "B223");
        assert_eq!(r.state.page, Page::Tools);
        assert_eq!(r.state.modal, Modal::None);
        assert!(all_text(&r).contains("磁盘空间不足"));
    }
}

#[test]
fn prepare_is_skipped_when_already_installed_or_source_missing() {
    // Installed copy: launch still starts directly without the preparation dialog.
    clear_sent();
    let mut state = first_run_state();
    state.installed = true;
    let mut r = rt_with(state, 1060., 684.);
    press(&mut r, "launch");
    assert_eq!(r.state.modal, Modal::None);
    assert!(r.state.busy);
    assert_eq!(r.state.phase, "正在准备游戏");
    assert_eq!(sent(), vec!["start".to_string()]);
    // No original folder: still routed to Tools with the notice and no start.
    clear_sent();
    let mut state = first_run_state();
    state.source.clear();
    let mut r = rt_with(state, 1060., 684.);
    press(&mut r, "launch");
    assert_eq!(r.state.page, Page::Tools);
    assert_eq!(r.state.modal, Modal::None);
    assert!(!r.state.busy);
    assert!(sent().is_empty());
    assert!(r.state.last_info.contains("请选择原版炉石"));
    // Checking the environment still works for an unprepared copy and never opens Prepare.
    clear_sent();
    r.update(|s, _| s.source = r"C:\Games\Hearthstone".into());
    frame(&mut r);
    press(&mut r, "check");
    assert_eq!(r.state.modal, Modal::None);
    assert!(r.state.busy);
    assert_eq!(r.state.phase, "正在检查环境");
    assert_eq!(sent(), vec!["check".to_string()]);
}

#[test]
fn config_copy_root_and_legacy_six_fields_are_compatible() {
    let mut s = State::default();
    let mut tx = Tx::default();
    // Legacy six-field config: no copy root yet, no custom flag, everything else still parsed.
    s.event("config\t0\tC:\\Games\\Hearthstone\t64\tsession.log\t0\t0", &mut tx);
    assert!(s.ready && !s.installed);
    assert_eq!(s.source, r"C:\Games\Hearthstone");
    assert_eq!(s.free, 64);
    assert_eq!(s.session_log, "session.log");
    assert_eq!(s.copy_root, "");
    assert!(!s.copy_custom);
    // New fields: 7 = final copy root, 8 == "1" means a custom location.
    s.event(
        "config\t0\tC:\\Games\\Hearthstone\t120\tsession.log\t0\t0\tD:\\FH\\GameCopy\t1",
        &mut tx,
    );
    assert_eq!(s.copy_root, r"D:\FH\GameCopy");
    assert!(s.copy_custom);
    assert_eq!(s.free, 120);
    s.event(
        "config\t0\tC:\\Games\\Hearthstone\t120\tsession.log\t0\t0\tC:\\ProgramData\\SoloStoneBoard-0123456789abcdef0123\\SoloStoneMods\t0",
        &mut tx,
    );
    assert_eq!(
        s.copy_root,
        r"C:\ProgramData\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods"
    );
    assert!(!s.copy_custom);
    // A legacy config arriving later clears the copy root instead of keeping stale data.
    s.event("config\t1\tC:\\Games\\Hearthstone\t87\tsession.log\t1\t0", &mut tx);
    assert!(s.installed && s.local_game && !s.battle_net);
    assert_eq!(s.copy_root, "");
    assert!(!s.copy_custom);
    // Unknown/blank trailing fields never break the parse.
    s.event("config\t0\tC:\\Games\t-1\tlog\t0\t0\t\t", &mut tx);
    assert_eq!(s.copy_root, "");
    assert!(!s.copy_custom);
    assert_eq!(s.free, -1);
}

#[test]
fn tools_shows_copy_location_and_prepare_entry_in_each_state() {
    for (w, h) in [(1060., 684.), (1360., 838.)] {
        let page = [0., 58., w, h - 58. - 39.];
        let assert_page_fits = |r: &Runtime<State>, label: &str| {
            for key in ["tools-card", "tools-result", "tools-side"] {
                let b = el(r, key).rect;
                assert!(box_inside(b, page), "{key} leaves the tools page ({label}) at {w}x{h}: {b:?}");
            }
        };
        // Uninstalled: original folder, copy location, change/reset entry and the prepare CTA.
        clear_sent();
        let mut r = rt_with(first_run_state(), w, h);
        press(&mut r, "nav-工具");
        assert_eq!(r.state.page, Page::Tools);
        assert_page_fits(&r, "uninstalled");
        let text = all_text(&r);
        for needle in [
            "原版游戏目录",
            r"C:\Program Files (x86)\Hearthstone",
            "副本位置",
            r"C:\ProgramData\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods",
            "副本盘空间",
            "87 GiB",
            "默认位置",
            "首次准备约需 13 GB，建议副本盘预留 15 GiB；请选择本地 NTFS 磁盘上的纯英文路径。",
            "准备并进入游戏",
            "首次准备约需 15 GiB，可在准备窗口选择位置",
        ] {
            assert!(text.contains(needle), "tools (uninstalled) missing {needle:?} at {w}x{h}");
        }
        assert!(!text.contains("系统盘空间"), "old 系统盘空间 label must be gone at {w}x{h}");
        texts_fit(
            &r,
            "tools-card",
            &[
                "原版游戏目录",
                r"C:\Program Files (x86)\Hearthstone",
                "副本位置",
                r"C:\ProgramData\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods",
                "准备并进入游戏",
            ],
        );
        for key in ["copy-location", "folder", "exe", "check", "launch"] {
            let b = visible_button(&r, key, w, h);
            assert!(box_inside(b, el(&r, "tools-card").rect), "{key} escapes the tools card at {w}x{h}");
        }
        assert!(r.find("copy-reset").is_none(), "default location has no reset action");
        clear_sent();
        press(&mut r, "copy-location");
        press(&mut r, "folder");
        press(&mut r, "exe");
        assert_eq!(
            sent(),
            vec!["copy-location".to_string(), "folder".to_string(), "browse".to_string()]
        );
        assert_eq!(r.state.page, Page::Tools);
        // The card's primary action opens the preparation dialog; nothing is copied yet.
        clear_sent();
        press(&mut r, "launch");
        assert_eq!(r.state.modal, Modal::Prepare);
        assert!(!r.state.busy);
        assert!(sent().is_empty());
        assert!(r.find("prepare-start").is_some());
        press(&mut r, "prepare-cancel");
        assert_eq!(r.state.modal, Modal::None);

        // Installed: the copy root is shown; launch still starts directly.
        let mut state = first_run_state();
        state.installed = true;
        let mut r = rt_with(state, w, h);
        let home = all_text(&r);
        assert!(home.contains("副本盘空间"), "home profile should say 副本盘空间 at {w}x{h}");
        assert!(!home.contains("系统盘空间"));
        press(&mut r, "nav-工具");
        assert_page_fits(&r, "installed");
        let text = all_text(&r);
        for needle in [
            "独立游戏副本",
            "副本位置",
            r"C:\ProgramData\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods",
            "默认位置",
            "进入游戏",
            "只检查环境",
        ] {
            assert!(text.contains(needle), "tools (installed) missing {needle:?} at {w}x{h}");
        }
        texts_fit(
            &r,
            "tools-card",
            &[
                "独立游戏副本",
                "副本位置",
                r"C:\ProgramData\SoloStoneBoard-0123456789abcdef0123\SoloStoneMods",
                "进入游戏",
            ],
        );
        assert!(r.find("copy-location").is_none());
        clear_sent();
        for (key, command) in [
            ("copy-copy-path", "location\tcopy\tcopy"),
            ("copy-open-folder", "location\tcopy\topen"),
            ("open-client", "location\tclient\topen"),
            ("open-saves", "location\tsaves\topen"),
            ("open-backups", "location\tbackups\topen"),
        ] {
            let button = visible_button(&r, key, w, h);
            assert!(box_inside(button, el(&r, "tools-card").rect));
            press(&mut r, key);
            assert_eq!(sent(), vec![command.to_string()]);
            clear_sent();
        }
        for key in ["launch", "check"] {
            visible_button(&r, key, w, h);
        }
        clear_sent();
        press(&mut r, "launch");
        assert_eq!(r.state.modal, Modal::None);
        assert!(r.state.busy);
        assert_eq!(sent(), vec!["start".to_string()]);

        // Installed but without a reported root: falls back to the older wording.
        let mut state = first_run_state();
        state.installed = true;
        state.copy_root.clear();
        state.copy_custom = false;
        let mut r = rt_with(state, w, h);
        press(&mut r, "nav-工具");
        assert!(all_text(&r).contains("已找到当前 Windows 账户的独立副本"));
        assert!(r.find("copy-copy-path").is_none() && r.find("copy-open-folder").is_none());
        assert!(!all_text(&r).contains("副本位置"));

        // Uninstalled with a custom location: the reset action appears and sends its command.
        let mut state = first_run_state();
        state.copy_root = r"D:\FreeHearthstone\GameCopy".into();
        state.copy_custom = true;
        state.free = 156;
        let mut r = rt_with(state, w, h);
        press(&mut r, "nav-工具");
        assert_page_fits(&r, "custom location");
        let text = all_text(&r);
        for needle in [
            r"D:\FreeHearthstone\GameCopy",
            "自定义位置",
            "恢复默认位置",
            "156 GiB",
            "准备并进入游戏",
        ] {
            assert!(text.contains(needle), "tools (custom) missing {needle:?} at {w}x{h}");
        }
        texts_fit(&r, "tools-card", &[r"D:\FreeHearthstone\GameCopy", "恢复默认位置"]);
        for key in ["copy-location", "copy-reset", "launch"] {
            visible_button(&r, key, w, h);
        }
        clear_sent();
        press(&mut r, "copy-reset");
        assert_eq!(sent(), vec!["copy-location-reset".to_string()]);
        assert_eq!(r.state.page, Page::Tools);
    }
}

#[test]
fn home_offline_and_gateway_scenes_make_offline_play_obvious() {
    for (w, h) in [(1060., 684.), (1360., 838.), (1700., 960.)] {
        // Offline selected on a prepared machine: offline is current and every offline cue shows.
        let mut s = State::default();
        scene("home-offline", &mut s);
        let r = rt_with(s, w, h);
        let page = el(&r, "page-首页").rect;
        for key in ["playstyle", "home-recent", "home-friends"] {
            assert!(box_inside(el(&r, key).rect, page), "{key} leaves home at {w}x{h}");
        }
        for key in ["playstyle-gateway", "playstyle-offline", "playstyle-host", "playstyle-join"] {
            visible_button(&r, key, w, h);
        }
        let text = all_text(&r);
        for needle in [
            "离线游玩",
            "不连服务器 · 本机收藏与存档",
            "离线游玩中",
            "不连大厅 · 本机收藏与存档照常可用",
            "副本盘空间",
            "进入游戏",
        ] {
            assert!(text.contains(needle), "home-offline missing {needle:?} at {w}x{h}");
        }
        texts_fit(&r, "playstyle-offline", &["离线游玩", "当前", "不连服务器 · 本机收藏与存档"]);
        texts_fit(&r, "playstyle-gateway", &["点击连接 · hub.example"]);
        texts_fit(&r, "home-friends", &["离线游玩中", "不连大厅 · 本机收藏与存档照常可用"]);
        let mut marked = Vec::new();
        for key in ["playstyle-gateway", "playstyle-offline", "playstyle-host", "playstyle-join"] {
            if texts_within(&r, key).iter().any(|e| e.text.as_deref() == Some("当前")) {
                marked.push(key);
            }
        }
        assert_eq!(marked, vec!["playstyle-offline"], "offline should be the only current card at {w}x{h}");

        // Default gateway on a first run: gateway is current, yet offline is offered in the same
        // strip and advertised by the hero, the hint and the empty friends panel.
        let mut s = State::default();
        scene("home-gateway", &mut s);
        let r = rt_with(s, w, h);
        let text = all_text(&r);
        for needle in [
            "对战服联机",
            "联机或离线均可",
            "点选切换 · 离线可玩",
            "离线游玩",
            "不连服务器 · 本机收藏与存档",
            "也可离线游玩",
            "准备并进入游戏",
        ] {
            assert!(text.contains(needle), "home-gateway missing {needle:?} at {w}x{h}");
        }
        texts_fit(&r, "playstyle-gateway", &["对战服联机", "当前", "服务器 · hub.example"]);
        texts_fit(&r, "playstyle-offline", &["离线游玩", "不连服务器 · 本机收藏与存档"]);
        texts_fit(&r, "home-friends", &["尚未连接大厅", "登录后查看同服玩家 · 也可离线游玩"]);
        for key in ["playstyle", "home-recent", "home-friends"] {
            assert!(
                box_inside(el(&r, key).rect, el(&r, "page-首页").rect),
                "{key} leaves home at {w}x{h} (gateway)"
            );
        }
    }
}

#[test]
fn preview_scenes_cover_play_styles_and_preparation_without_breaking_existing_ones() {
    let names: Vec<&str> = preview::SCENES.iter().map(|(name, _)| *name).collect();
    for required in [
        "updates",
        "puzzles",
        "host-ready",
        "host-login",
        "join-login",
        "connection",
        "collection",
        "library",
        "home",
        "rank",
        "empty",
        "profile",
        "data",
        "play",
        "rules",
        "social",
        "tools",
        "backup",
        "backup-import",
        "login",
        "progress",
        "win",
        "home-offline",
        "home-gateway",
        "home-host",
        "prepare",
        "prepare-custom",
        "tools-setup",
        "tools-custom-location",
    ] {
        assert!(names.contains(&required), "missing preview scene: {required}");
    }
    let mut s = State::default();
    scene("home", &mut s);
    assert!(s.ready && s.live && s.online() && s.settings.kind == "gateway");
    assert!(!s.copy_root.is_empty() && !s.copy_custom);
    let mut s = State::default();
    scene("home-offline", &mut s);
    assert!(s.ready && s.installed && !s.live);
    assert_eq!(s.settings.kind, "offline");
    assert_eq!(s.settings.label, "离线");
    assert!(!s.copy_root.is_empty() && !s.copy_custom && s.free >= 15);
    let mut s = State::default();
    scene("home-gateway", &mut s);
    assert!(s.ready && !s.live && !s.installed);
    assert_eq!(s.settings.kind, "gateway");
    assert_eq!(s.settings.address, "hub.example");
    assert_eq!(s.settings.presets, vec!["hub.example".to_string()]);
    assert!(s.source.contains("Hearthstone") && !s.copy_root.is_empty());
    let mut s = State::default();
    scene("prepare", &mut s);
    assert_eq!(s.modal, Modal::Prepare);
    assert!(!s.busy && !s.live);
    assert!(s.installed == false && !s.source.is_empty());
    let mut s = State::default();
    scene("prepare-custom", &mut s);
    assert_eq!(s.modal, Modal::Prepare);
    assert!(s.copy_custom && s.copy_root == preview::CUSTOM_COPY_ROOT);
    assert!(s.last_info.contains("点击开始准备后才会复制并校验"));
    let mut s = State::default();
    scene("tools", &mut s);
    assert_eq!(s.page, Page::Tools);
    assert!(s.installed && !s.copy_custom && !s.copy_root.is_empty());
    let mut s = State::default();
    scene("tools-custom-location", &mut s);
    assert_eq!(s.page, Page::Tools);
    assert!(!s.installed && s.copy_custom);
    assert_eq!(s.copy_root, preview::CUSTOM_COPY_ROOT);
    let mut s = State::default();
    scene("home-host", &mut s);
    assert_eq!(s.settings.kind, "host");
    assert_eq!(s.settings.address, "192.0.2.8:17890");
    // Every scene still builds a valid state and renders at the minimum size without panicking.
    for (name, f) in preview::SCENES {
        let mut s = State::default();
        f(&mut s);
        let mut rt = Runtime::new(s, ui::view, (1060., 684.), Env { system_dark: true, scale: 1. });
        rt.frame(1. / 60.);
        rt.frame(1. / 60.);
        let _ = name;
    }
}

fn catalog_rows(r: &mut Runtime<State>, decks: &[(&str, &str, &str, u8, usize)]) {
    r.update(|s, tx| {
        s.event("book-begin\tblack-empire", tx);
        let mut details_after_end = Vec::new();
        for (i, (title, class, format, pending, items)) in decks.iter().enumerate() {
            let id = format!("{i:064x}");
            s.event(
                &format!("book-row\t{id}\t{title}\t{class}\t{format}\t30\t6\t{pending}"),
                tx,
            );
            if *items > 0 {
                let details = (0..*items)
                    .map(|n| format!("1 × 卡牌 {n}"))
                    .collect::<Vec<_>>()
                    .join("|");
                details_after_end.push((id, details));
            }
        }
        s.event(&format!("book-end\t{}", decks.len()), tx);
        // The backend answers `book-end` by selecting the first deck and requesting its detail.
        for (id, details) in details_after_end {
            s.event(&format!("book-detail\t{id}\t{details}"), tx);
        }
    });
    frame(r);
}

#[test]
fn library_batch_selection_drives_delete_export_and_filter_scope() {
    let mut r = rt(false, 1160., 760.);
    press(&mut r, "nav-牌库");
    catalog_rows(
        &mut r,
        &[
            ("远航", "潜行者", "1", 0, 3),
            ("星界旅人", "德鲁伊", "1", 2, 3),
            ("冰霜试验", "法师", "2", 0, 3),
            ("风暴前线", "萨满", "2", 0, 3),
        ],
    );
    let id = |i: usize| format!("{i:064x}");
    clear_sent();
    press(&mut r, &format!("book-item-{}", id(1)));
    assert_eq!(r.state.book.selected, id(1));
    clear_sent();
    // A checkbox toggles selection without changing the detail pane or emitting anything.
    press(&mut r, &format!("book-check-{}", id(0)));
    assert_eq!(r.state.book.selected, id(1));
    assert_eq!(r.state.book.marked, vec![id(0)]);
    assert!(sent().is_empty(), "ticking a deck must stay local: {:?}", sent());
    press(&mut r, &format!("book-check-{}", id(2)));
    assert_eq!(r.state.book.marked, vec![id(0), id(2)]);
    // Export only what is visibly ticked, in list order.
    clear_sent();
    press(&mut r, "book-export-selected");
    assert_eq!(
        sent(),
        vec![format!("book-export-selected\t{}\t{}", id(0), id(2))]
    );
    // The batch delete dialog names the exact ticked decks; confirming sends one batch command.
    r.update(|s, tx| {
        s.event("book-detail\told\t错局内容", tx);
    });
    press(&mut r, "book-delete-open");
    assert_eq!(
        r.state.modal,
        Modal::DeleteDecks(vec![id(0), id(2)])
    );
    assert!(r.find("confirm-book").is_some());
    let dialog_text = all_text(&r);
    assert!(
        dialog_text.contains("2 套套牌") && dialog_text.contains("archive") && dialog_text.contains("可恢复"),
        "batch delete must explain recoverability: {dialog_text}"
    );
    clear_sent();
    press(&mut r, "confirm-book");
    assert_eq!(r.state.modal, Modal::None);
    assert_eq!(sent(), vec![format!("book-delete\t{}\t{}", id(0), id(2))]);
    assert!(r.state.book.marked.is_empty());
    // Select-all works on the rows still shown, and switching filter clears cross-filter ticks.
    press(&mut r, "book-mark-all");
    assert_eq!(
        r.state.book.marked,
        vec![id(0), id(1), id(2), id(3)]
    );
    press(&mut r, "book-mark-all");
    assert!(r.state.book.marked.is_empty());
    press(&mut r, &format!("book-check-{}", id(0)));
    press(&mut r, "book-filter-2");
    assert!(r.state.book.marked.is_empty());
    assert!(r.find(&format!("book-item-{}", id(0))).is_none());
    assert!(r.find(&format!("book-item-{}", id(2))).is_some());
    press(&mut r, "book-mark-all");
    assert_eq!(r.state.book.marked, vec![id(2), id(3)]);
    // A single-row delete goes through the same recoverable command.
    press(&mut r, "book-filter-0");
    press(&mut r, &format!("book-item-{}", id(1)));
    press(&mut r, "book-archive");
    assert_eq!(r.state.modal, Modal::ArchiveDeck(id(1)));
    clear_sent();
    press(&mut r, "confirm-book");
    assert_eq!(sent(), vec![format!("book-delete\t{}", id(1))]);
    assert_eq!(r.state.modal, Modal::None);
}

#[test]
fn library_long_press_drag_commits_visible_row_move() {
    let mut r = rt(false, 1160., 760.);
    press(&mut r, "nav-牌库");
    catalog_rows(
        &mut r,
        &[
            ("远航", "潜行者", "1", 0, 3),
            ("星界旅人", "德鲁伊", "1", 2, 3),
            ("冰霜试验", "法师", "2", 0, 3),
            ("风暴前线", "萨满", "2", 0, 3),
        ],
    );
    let id = |i: usize| format!("{i:064x}");
    let rect = |r: &Runtime<State>, i: usize| el(r, &format!("book-item-{}", id(i))).rect;
    let center = |rect: [f32; 4]| (rect[0] + rect[2] * 0.5, rect[1] + rect[3] * 0.5);
    clear_sent();
    let (x, y) = center(rect(&r, 0));
    r.pointer_down(x, y);
    // Hold past the long-press threshold without moving: a normal click must not fire yet.
    for _ in 0..28 {
        r.frame(1.0 / 60.0);
    }
    assert!(
        r.state.book.drag.is_some(),
        "holding a row should arm the reorder gesture"
    );
    assert!(sent().is_empty(), "arming drag must not select/commit: {:?}", sent());
    // Drag down into row 2; the gesture target follows the hovered row.
    let (to_x, to_y) = center(rect(&r, 2));
    r.pointer_move(to_x, to_y);
    frame(&mut r);
    let drag = r.state.book.drag.as_ref().expect("drag remains active");
    assert_eq!((drag.from, drag.target), (0, 2));
    assert!(all_text(&r).contains("正在拖动") && all_text(&r).contains("将移至第 3 位"));
    r.pointer_up(to_x, to_y);
    frame(&mut r);
    assert!(r.state.book.drag.is_none());
    assert_eq!(
        sent(),
        vec![format!("book-move\t{}\t{}\tafter", id(0), id(2))]
    );
    // Dragging upward places the source before the target, in the filtered list too.
    press(&mut r, "book-filter-2");
    let (x, y) = center(rect(&r, 3));
    r.pointer_down(x, y);
    for _ in 0..28 {
        r.frame(1.0 / 60.0);
    }
    assert!(r.state.book.drag.is_some());
    clear_sent();
    let (to_x, to_y) = center(rect(&r, 2));
    r.pointer_move(to_x, to_y);
    frame(&mut r);
    assert_eq!(
        r.state.book.drag.as_ref().map(|g| (g.from, g.target)),
        Some((1, 0))
    );
    r.pointer_up(to_x, to_y);
    frame(&mut r);
    assert_eq!(
        sent(),
        vec![format!("book-move\t{}\t{}\tbefore", id(3), id(2))]
    );
    // A press released without moving past its own row is not a reorder.
    clear_sent();
    let (x, y) = center(rect(&r, 2));
    r.pointer_down(x, y);
    for _ in 0..28 {
        r.frame(1.0 / 60.0);
    }
    r.pointer_up(x, y);
    frame(&mut r);
    assert!(r.state.book.drag.is_none() && sent().is_empty());
}

fn scrollbar_parts(rt: &Runtime<State>, area_key: &str) -> (rune::ElementInfo, rune::ElementInfo) {
    let area = el(rt, area_key);
    let prefix = format!("{}/", area.path);
    let track = rt
        .elements()
        .into_iter()
        .find(|e| e.key.as_deref() == Some("scroll-bar") && e.path.starts_with(&prefix))
        .unwrap_or_else(|| panic!("no scroll-bar under {area_key}"));
    let thumb_prefix = format!("{}/", track.path);
    let thumb = rt
        .elements()
        .into_iter()
        .find(|e| e.key.as_deref() == Some("thumb") && e.path.starts_with(&thumb_prefix))
        .unwrap_or_else(|| panic!("no thumb under {area_key}"));
    (track, thumb)
}
fn assert_scrollbar(rt: &Runtime<State>, area_key: &str) -> (rune::ElementInfo, rune::ElementInfo) {
    let area = el(rt, area_key).rect;
    let (track, thumb) = scrollbar_parts(rt, area_key);
    assert!(
        track.rect[2] >= 13.5 && track.rect[3] > 20. && thumb.rect[2] >= 6.5 && thumb.rect[3] >= 35.5,
        "scrollbar {area_key} must stay visible and grabbable: track {:?}, thumb {:?}",
        track.rect,
        thumb.rect
    );
    assert!(
        track.opacity > 0.99 && thumb.opacity > 0.99 && track.fill.a > 0.99 && thumb.fill.a > 0.99,
        "scrollbar {area_key} must be opaque at rest"
    );
    assert!(
        track.rect[0] >= area[0] && track.rect[0] + track.rect[2] <= area[0] + area[2] + 0.6
            && track.rect[1] >= area[1] - 0.6 && track.rect[1] + track.rect[3] <= area[1] + area[3] + 0.6,
        "track leaves {area_key}: track {:?}, viewport {area:?}",
        track.rect
    );
    (track, thumb)
}

#[test]
fn game_puzzle_request_targets_the_viewed_revision_once() {
    let mut r = rt(false, 1060., 684.);
    press(&mut r, "nav-谜题");
    r.update(|s, _| {
        s.installed = true;
        crate::puzzles::event(s, "puzzle-view", include_str!("qa-puzzle.json"));
    });
    frame(&mut r);
    let revision = crate::model::num(&r.state.puzzles.data, "revision");
    visible_button(&r, "puzzle-game", 1060., 684.);
    model::clear_sent();
    press(&mut r, "puzzle-game");
    press(&mut r, "puzzle-game");
    assert_eq!(model::sent(), vec![format!("puzzle\tgame\t{revision}")]);
}
#[test]
fn bulk_commands_pass_the_real_wire_limit_in_one_message() {
    let ids: Vec<_> = (0..=1000).map(|n| format!("{n:064x}")).collect();
    for command in ["book-delete", "book-export-selected"] {
        for n in [1, 11, 12, 1000] {
            let line = format!("{command}\t{}", ids[..n].join("\t"));
            model::clear_sent();
            model::send(&line);
            assert_eq!(model::sent(), vec![line]);
        }
        model::clear_sent();
        model::send(&format!("{command}\t{}", ids.join("\t")));
        model::send(&format!("{command}\t{}\tbad", ids[0]));
        model::send(command);
        assert!(model::sent().is_empty());
    }
}
#[test]
fn dragging_across_the_bottom_edge_reaches_decks_outside_the_original_view() {
    let mut state = State::default();
    scene("book-scroll", &mut state);
    let mut r = rt_with(state, 1060., 684.);
    r.poll = Some(model::poll);
    frame(&mut r);
    let visible = el(&r, "book-scroll-0-scroll-area").rect;
    let first_id = format!("{:064x}", 0);
    let first = el(&r, &format!("book-item-{first_id}")).rect;
    let x = first[0] + first[2] / 2.;
    let edge = visible[1] + visible[3] - 3.;
    model::clear_sent();
    r.pointer_down(x, first[1] + 28.);
    for _ in 0..28 { r.frame(1. / 60.); }
    r.pointer_move(x, edge);
    for _ in 0..60 { r.frame(1. / 60.); }
    let to = r.state.book.drag.as_ref().unwrap().target;
    assert!(to >= 6, "stationary edge drag should reveal later rows: {to}");
    r.pointer_up(x, edge);
    frame(&mut r);
    assert_eq!(model::sent(), vec![format!("book-move\t{first_id}\t{to:064x}\tafter")]);
}
#[test]
fn preset_list_scrolls_without_clipping_the_dialog() {
    let mut s = State::default();
    scene("sites", &mut s);
    let mut r = rt_with(s, 1060., 684.);
    frame(&mut r);
    let body = el(&r, "dialog-body").rect;
    assert!(body[1] >= 10. && body[1] + body[3] <= 674., "dialog: {body:?}");
    let (_, start) = assert_scrollbar(&r, "preset-list-scroll-area");
    let area = el(&r, "preset-list-scroll-area").rect;
    r.wheel(area[0] + 31., area[1] + 32., -560.);
    for _ in 0..24 {
        r.frame(1. / 60.);
    }
    let (_, end) = assert_scrollbar(&r, "preset-list-scroll-area");
    assert!(end.rect[1] > start.rect[1] + 2.);
    visible_button(&r, "preset-remove-4", 1060., 684.);
    visible_button(&r, "site-save", 1060., 684.);
}
#[test]
fn every_scroll_surface_uses_the_persistent_tavern_scrollbar() {
    // Library: both deck rows and the card breakdown overflow and reserve a clear gutter.
    let mut r = rt(false, 1160., 760.);
    press(&mut r, "nav-牌库");
    catalog_rows(
        &mut r,
        &(0..20)
            .map(|i| {
                (
                    ["远航", "星界旅人", "冰霜试验", "风暴前线"][i % 4],
                    "法师",
                    "2",
                    0,
                    40,
                )
            })
            .collect::<Vec<_>>(),
    );
    let (_, before) = assert_scrollbar(&r, "book-scroll-0-scroll-area");
    let area = el(&r, "book-scroll-0-scroll-area").rect;
    r.wheel(area[0] + area[2] * 0.5, area[1] + area[3] * 0.5, -120.);
    for _ in 0..24 {
        r.frame(1. / 60.);
    }
    let (_, after) = assert_scrollbar(&r, "book-scroll-0-scroll-area");
    assert!(
        after.rect[1] > before.rect[1] + 2.,
        "wheel scrolling should move the persistent thumb: {:?} -> {:?}",
        before.rect,
        after.rect
    );
    assert_scrollbar(&r, "book-cards-0000000000000000000000000000000000000000000000000000000000000000-scroll-area");

    // Leaderboard, match history, play deck picker and friends roster.
    let mut r = rt(true, 1160., 760.);
    press(&mut r, "nav-排行");
    assert_scrollbar(&r, "ranks-1-0-scroll-area");
    press(&mut r, "nav-数据");
    assert_scrollbar(&r, "history-list-mode-0-scroll-area");
    press(&mut r, "nav-对战");
    assert_scrollbar(&r, &format!("decks-{}-scroll-area", r.state.current_game_mode));
    press(&mut r, "nav-好友");
    assert_scrollbar(&r, "roster-list-scroll-area");

    // Subtask modal list: the wrapper is present; an overflowing archive preview gets the same bar.
    press(&mut r, "nav-工具");
    press(&mut r, "local-data");
    assert_eq!(r.state.modal, Modal::Backup);
    r.update(|s, tx| {
        s.event(
            "backup-preview-begin\tpreview.fhb\t2026-12-25 21:30\t12\t9000",
            tx,
        );
        for i in 0..12u64 {
            s.event(&format!("backup-archive-item\tplatform\t1\t{}", 243 + i), tx);
        }
        s.event("backup-preview-done", tx);
    });
    frame(&mut r);
    assert_scrollbar(&r, "backup-list-scroll-area");
}

#[test]
fn ranked_ladder_shows_mmr_and_normal_stats_stay_unranked() {
    let mut r = rt(true, 1160., 760.);
    press(&mut r, "nav-排行");
    let ladder = all_text(&r);
    assert!(
        ladder.contains("MMR") && ladder.contains("无段位保护") && ladder.contains("每局重算"),
        "the ladder must present MMR and no-protection rules: {ladder}"
    );
    assert!(
        !ladder.contains("天梯星") && !ladder.contains("普通战绩") && !ladder.contains("胜场榜"),
        "old stars or a normal-mode ladder must be gone: {ladder}"
    );
    assert!(r.find("rank-mode-0").is_none());
    assert!(r.find("rank-mode-1").is_some() && r.find("rank-mode-2").is_some());
    // The sample's top player is 2190; a four-digit live MMR is rendered, not a star count.
    assert!(texts_within(&r, "podium-1")
        .iter()
        .any(|e| e.text.as_deref() == Some("2190")));
    assert!(all_text(&r).contains("MMR 2079"), "self row in ladder footer");
    press(&mut r, "rank-line-4");
    assert_eq!(r.state.modal, Modal::Profile(4));
    let profile = all_text(&r);
    assert!(
        profile.contains("MMR") && profile.contains("2079") && profile.contains("偏差 ±74"),
        "profile detail should explain rating and deviation: {profile}"
    );
    press(&mut r, "dismiss");

    // The data page still has a normal-mode record, but it says outright that it is not ranked.
    press(&mut r, "nav-数据");
    let data = all_text(&r);
    assert!(data.contains("不计排名") && data.contains("标准普通") && data.contains("狂野普通"));
    clear_sent();
    press(&mut r, "stats-0");
    assert_eq!(r.state.page, Page::Data);
    assert!(r.state.last_info.contains("不计入排名"));
    assert_eq!(r.state.history_mode, 1);
    press(&mut r, "stats-3");
    assert_eq!(r.state.page, Page::Data);
    assert_eq!(r.state.history_mode, 4);
    assert!(r.state.last_info.contains("狂野普通"));
    assert_eq!(model::num(r.state.unranked("wild_casual").unwrap(), "wins"), 6);
    assert!(r.state.personal("wild_casual").is_none());
    press(&mut r, "hist-mode-0");
    press(&mut r, "stats-2");
    assert_eq!(r.state.page, Page::Rank);
    assert_eq!(r.state.mode, 2);
}

#[test]
fn provisional_ranked_players_see_placement_progress_not_a_stars_row() {
    let mut s = State::default();
    preview::sample(&mut s);
    let mut tx = Tx::default();
    s.event(
        r#"table	{"season":"all","available":["2026-12"],"ranks":[],"history":[],"participants":1,"updated_utc":1798154880,"unranked":[{"mode":"standard_casual","wins":2,"losses":1,"ties":0,"streak":1}],"placements":[{"mode":"standard_ranked","games":4,"required":10}]}"#,
        &mut tx,
    );
    s.page = Page::Rank;
    s.mode = 1;
    let mut r = rt_with(s, 1160., 760.);
    let ladder = all_text(&r);
    assert!(
        ladder.contains("定级中 4 / 10 场") && ladder.contains("完成定级后进入天梯"),
        "placement progress must be explicit: {ladder}"
    );
    assert!(!ladder.contains("天梯星") && ladder.contains("虚位以待"));
    press(&mut r, "nav-数据");
    let data = all_text(&r);
    assert!(
        data.contains("定级中 4/10")
            && data.contains("定级赛进行中")
            && data.contains("4\n场")
            && data.contains("不计排名"),
        "data cards should show placement for ranked and no rank for normal: {data}"
    );
}

#[test]
fn automatic_update_prompts_are_acknowledged_and_retried_only_when_idle() {
    // Startup auto check: while checking nothing opens. When the newer release is announced on
    // the idle home screen the release dialog opens and the UI acknowledges the offer.
    let mut s = State::default();
    let mut tx = Tx::default();
    clear_sent();
    s.event("release\t0.9.0-preview.16\t\t正在检查更新…\t1\t-1\t0\t1", &mut tx);
    assert_eq!(s.modal, Modal::None);
    assert!(s.settings.checking && s.settings.latest.is_empty());
    assert!(
        sent().iter().all(|m| !m.starts_with("release-ack")),
        "no acknowledgement while the check is still running: {:?}",
        sent()
    );
    s.event(
        "release\t0.9.0-preview.16\t0.9.0-preview.17\t发现新版本 0.9.0-preview.17。\t1\t-1\t1\t0\tportable\t0\t",
        &mut tx,
    );
    assert_eq!(s.modal, Modal::Release, "an automatic offer must surface on its own");
    assert_eq!(s.settings.latest, "0.9.0-preview.17");
    assert!(!s.settings.checking && !s.settings.staged && s.settings.mode == "portable");
    assert!(
        sent().iter().any(|m| m.starts_with("release-ack\t1")),
        "shown offer must be acknowledged so it is not retried: {:?}",
        sent()
    );
    // A retry while the dialog is already open is acknowledged too, never stacked or dropped.
    clear_sent();
    s.event("release\t0.9.0-preview.16\t0.9.0-preview.17\t发现新版本\t1\t-1\t1\t0", &mut tx);
    assert_eq!(s.modal, Modal::Release);
    assert!(sent().iter().any(|m| m == "release-ack\t1\t0.9.0-preview.17"));
    // Dismissing the dialog keeps the offer in the footer; it is not opened again for the same tag.
    s.modal = Modal::None;
    clear_sent();
    s.event("release\t0.9.0-preview.16\t0.9.0-preview.17\t发现新版本\t1\t-1\t0\t0", &mut tx);
    assert_eq!(s.modal, Modal::None);
    assert_eq!(s.settings.latest, "0.9.0-preview.17");
    assert!(sent().is_empty(), "an unannounced release event must not send an acknowledgement");
    // While a game/login dialog owns the screen the prompt must not steal focus; the launcher is
    // told to retry later instead of dropping the offer.
    let mut live = State::default();
    let mut live_tx = Tx::default();
    live.event("game\tready", &mut live_tx);
    live.event("login\t{}", &mut live_tx);
    assert_eq!(live.modal, Modal::Login);
    clear_sent();
    live.event(
        "release\t0.9.0-preview.16\t0.9.0-preview.17\t发现新版本\t1\t-1\t1\t0\tportable\t0\t",
        &mut live_tx,
    );
    assert_eq!(live.modal, Modal::Login, "a live game keeps its login dialog");
    assert_eq!(live.settings.latest, "0.9.0-preview.17");
    assert!(
        sent().iter().any(|m| m.starts_with("release-ack\t0")),
        "busy UI must ask the launcher to retry: {:?}",
        sent()
    );
    // Any other open modal also defers the prompt.
    let mut other = State::default();
    let mut other_tx = Tx::default();
    crate::settings::open(&mut other);
    assert_eq!(other.modal, Modal::Connection);
    clear_sent();
    other.event(
        "release\t0.9.0-preview.16\t0.9.0-preview.17\t发现新版本\t1\t-1\t1\t0\tportable\t0\t",
        &mut other_tx,
    );
    assert_eq!(other.modal, Modal::Connection);
    assert!(sent().iter().any(|m| m == "release-ack\t0\t0.9.0-preview.17"));
}

#[test]
fn preset_sites_are_listed_checked_added_and_deleted_from_the_connection_dialog() {
    let mut r = rt(false, 1060., 684.);
    r.update(|s, tx| {
        s.event(
            "connection\tgateway\thub.example\thub.example\t0\thub.example,alt.example:18443\t\thub.example|ok|86;alt.example:18443|dns|-1\t0\thub.example",
            tx,
        )
    });
    press(&mut r, "footer-server");
    assert_eq!(r.state.modal, Modal::Connection);
    let text = all_text(&r);
    assert!(
        text.contains("预设站点（2）") && text.contains("hub.example") && text.contains("alt.example:18443"),
        "presets must be listed, not hidden behind a cycle button: {text}"
    );
    assert!(text.contains("内置") && text.contains("自定义"), "packaged and user sites are distinguishable: {text}");
    assert!(text.contains("当前") && text.contains("已选用"), "current and chosen sites are marked: {text}");
    assert!(
        text.contains("可连通 · 需要测试码 · 86 ms"),
        "reachability and latency must be shown per site: {text}"
    );
    assert!(text.contains("无法解析域名"), "unreachable site state must be explicit: {text}");
    assert!(r.state.settings.preset_status.iter().any(|p| p.address == "hub.example" && p.ms == 86 && p.state == "ok"));
    for id in ["preset-check-all", "preset-add-toggle", "preset-reset", "preset-use-1", "preset-check-1", "preset-remove-0"] {
        visible_button(&r, id, 1060., 684.);
    }
    clear_sent();
    press(&mut r, "preset-check-all");
    assert_eq!(sent().first().map(String::as_str), Some("preset-check"));
    clear_sent();
    press(&mut r, "preset-check-1");
    assert_eq!(sent().first().map(String::as_str), Some("preset-check\talt.example:18443"));
    clear_sent();
    press(&mut r, "preset-use-1");
    assert_eq!(r.state.settings.entry.text, "alt.example:18443");
    assert_eq!(r.state.settings.pin.text, "");
    assert!(sent().is_empty(), "choosing a preset only fills the editor until save");
    clear_sent();
    press(&mut r, "preset-remove-0");
    assert_eq!(sent().first().map(String::as_str), Some("preset-remove\thub.example"));
    clear_sent();
    press(&mut r, "preset-reset");
    assert_eq!(sent().first().map(String::as_str), Some("preset-reset"));
    // Adding a site: the form replaces the list so the dialog keeps its height; empty input is
    // refused locally, valid input is sent to the launcher which owns validation and persistence.
    press(&mut r, "preset-add-toggle");
    assert!(r.state.settings.preset_adding);
    r.update(|s, _| {
        s.settings.preset_addr = TextEdit::new("   ");
        s.settings.preset_pin = TextEdit::new("");
    });
    clear_sent();
    press(&mut r, "preset-add");
    assert!(sent().is_empty(), "an empty address must not reach the launcher");
    assert!(!r.state.settings.error.is_empty());
    assert!(r.state.settings.preset_adding, "a rejected form stays open");
    r.update(|s, _| {
        s.settings.preset_addr = TextEdit::new("https://new.example/hs/play");
        s.settings.preset_pin = TextEdit::new("a");
    });
    clear_sent();
    press(&mut r, "preset-add");
    assert_eq!(
        sent().first().map(String::as_str),
        Some("preset-add\thttps://new.example/hs/play\ta")
    );
    assert!(r.state.settings.preset_adding, "the form waits for the launcher's confirmation");
    assert_eq!(r.state.settings.preset_addr.text, "https://new.example/hs/play");
    // The launcher lists the new site and acknowledges the saved address in field 10.
    r.update(|s, tx| {
        s.event(
            "connection\tgateway\thub.example\thub.example\t0\thub.example,alt.example:18443,new.example\t\thub.example|ok|86\t0\thub.example\tnew.example",
            tx,
        )
    });
    frame(&mut r);
    assert!(!r.state.settings.preset_adding && r.state.settings.preset_addr.text.is_empty() && r.state.settings.preset_pin.text.is_empty());
    let added = all_text(&r);
    assert!(added.contains("预设站点（3）") && added.contains("new.example"));
    press(&mut r, "preset-add-toggle");
    press(&mut r, "preset-add-cancel");
    assert!(!r.state.settings.preset_adding);
    // The launcher answers with the new layered list; a site that just failed a check shows it.
    r.update(|s, tx| {
        s.event(
            "connection\tgateway\thub.example\thub.example\t0\thub.example,alt.example:18443,new.example\t\thub.example|ok|86;new.example|missing|240\t0\thub.example",
            tx,
        )
    });
    frame(&mut r);
    let updated = all_text(&r);
    assert!(updated.contains("预设站点（3）") && updated.contains("new.example"));
    assert!(
        updated.contains("未找到对战网关 · 240 ms"),
        "a site without /hs/play must not look reachable: {updated}"
    );
    // While a one-click check is running, new checks are not stacked and the row says so.
    r.update(|s, tx| {
        s.event(
            "connection\tgateway\thub.example\thub.example\t0\thub.example,alt.example:18443\t\t\t1\thub.example",
            tx,
        )
    });
    frame(&mut r);
    let checking = all_text(&r);
    assert!(checking.contains("正在检查连通性…") && checking.contains("检查中…"), "checking state: {checking}");
    clear_sent();
    press(&mut r, "preset-check-0");
    assert!(sent().is_empty(), "no overlapping probes");
}

#[test]
fn release_pipeline_chooses_mode_and_only_applies_a_staged_release() {
    let mut state = State::default();
    state.settings.version = "0.9.0-preview.16".into();
    state.settings.latest = "0.9.0-preview.17".into();
    state.settings.message = "发现新版本 0.9.0-preview.17。".into();
    let mut r = rt_with(state, 1060., 684.);
    press(&mut r, "versions");
    assert_eq!(r.state.modal, Modal::Release);
    let text = all_text(&r);
    assert!(text.contains("更新方式") && text.contains("免安装版") && text.contains("安装版"), "mode choice: {text}");
    assert!(
        text.contains("免安装版：程序解压到当前用户目录下的独立版本文件夹"),
        "default mode is portable and its target directory is described: {text}"
    );
    assert!(text.contains("不会在游戏运行时替换或覆盖当前程序"));
    assert!(r.find("get-cnb").is_some() && r.find("get-github").is_some());
    assert!(r.find("update-apply").is_none(), "nothing staged yet: only the download choices are offered");
    for id in ["mode-portable", "mode-installed", "get-cnb", "get-github", "toggle-version", "check-version", "update-folder"] {
        visible_button(&r, id, 1060., 684.);
    }
    clear_sent();
    press(&mut r, "toggle-version");
    assert_eq!(sent().first().map(String::as_str), Some("release-auto\t0"));
    clear_sent();
    press(&mut r, "mode-installed");
    assert_eq!(sent().first().map(String::as_str), Some("release-mode\tinstalled"));
    clear_sent();
    press(&mut r, "mode-portable");
    assert_eq!(sent().first().map(String::as_str), Some("release-mode\tportable"));
    clear_sent();
    press(&mut r, "get-cnb");
    assert_eq!(sent().first().map(String::as_str), Some("release-update\tcnb"));
    // The launcher reports progress while downloading and extracting; the progress bar replaces
    // the download buttons and cancellation stays available.
    r.update(|s, tx| {
        s.event(
            "release\t0.9.0-preview.16\t0.9.0-preview.17\t下载完成，正在复核签名摘要并解压到独立版本目录…\t1\t42\t0\t0\tinstalled\t0\t",
            tx,
        )
    });
    frame(&mut r);
    let progress = all_text(&r);
    assert!(progress.contains("42%") && progress.contains("正在下载并校验、解压更新"));
    assert!(r.find("update-stop").is_some() && r.find("get-cnb").is_none() && r.find("update-apply").is_none());
    // A verified release staged for the installed mode offers an explicit switch and rollback.
    r.update(|s, tx| {
        s.event(
            "release\t0.9.0-preview.16\t0.9.0-preview.17\t新版本已通过校验并解压完成（安装版）。\t1\t-1\t0\t0\tinstalled\t1\t0.9.0-preview.15",
            tx,
        )
    });
    frame(&mut r);
    assert_eq!(r.state.settings.mode, "installed");
    assert!(r.state.settings.staged && r.state.settings.previous == "0.9.0-preview.15");
    assert!(r.find("get-cnb").is_none() && r.find("get-github").is_none());
    let staged = all_text(&r);
    assert!(
        staged.contains("立即更新并重启") && staged.contains("回退到 0.9.0-preview.15") && staged.contains("安装版：程序放入"),
        "staged actions and mode description: {staged}"
    );
    for id in ["update-apply", "update-rollback", "mode-installed", "mode-portable"] {
        visible_button(&r, id, 1060., 684.);
    }
    clear_sent();
    press(&mut r, "update-apply");
    assert_eq!(sent().first().map(String::as_str), Some("release-apply"));
    clear_sent();
    press(&mut r, "update-rollback");
    assert_eq!(sent().first().map(String::as_str), Some("release-rollback"));
    // Switching mode while a game is live is refused, and so is applying or rolling back.
    r.update(|s, tx| s.event("game\tready", tx));
    for id in ["update-apply", "update-rollback", "mode-portable"] {
        clear_sent();
        press(&mut r, id);
        assert!(sent().is_empty(), "{id} must not reach the launcher while the game is running");
        assert!(r.state.last_info.contains("退出"), "live guard explains why: {}", r.state.last_info);
    }
    // After updating, the up-to-date state (no pending release) still offers the kept previous
    // version for rollback; switching to it is guarded by the same live check.
    r.update(|s, tx| s.event("offline\t游戏已退出", tx));
    frame(&mut r);
    press(&mut r, "versions");
    assert_eq!(r.state.modal, Modal::Release);
    r.update(|s, tx| {
        s.event(
            "release\t0.9.0-preview.17\t\t已是最新版本。\t1\t-1\t0\t0\tinstalled\t0\t0.9.0-preview.16",
            tx,
        )
    });
    frame(&mut r);
    assert!(r.find("update-apply").is_none() && r.find("get-cnb").is_none());
    assert!(r.find("update-rollback").is_some(), "rollback must stay available when up to date");
    assert!(all_text(&r).contains("回退到 0.9.0-preview.16"));
    clear_sent();
    press(&mut r, "update-rollback");
    assert_eq!(sent().first().map(String::as_str), Some("release-rollback"));
}

#[test]
fn remembered_login_requires_consent_and_is_scoped_to_the_saved_gateway() {
    for (w, h) in [(1060., 684.), (1360., 838.), (1700., 960.)] {
        let mut r = rt(false, w, h);
        r.update(|s, tx| {
            s.event("connection\tgateway\thub.example\thub.example\t0\thub.example,alt.example", tx);
            s.event("game\tready", tx);
            s.event("login\t{\"rejected\":false}", tx);
            s.who = TextEdit::new("测试玩家");
            s.ticket = SecretInput::new("b".repeat(24));
        });
        frame(&mut r);
        let checkbox = el(&r, "remember-login");
        assert_eq!(checkbox.role, "checkbox");
        assert!(box_inside(checkbox.rect, el(&r, "dialog-body").rect));
        visible_button(&r, "submit-login", w, h);
        assert!(!r.state.remember_access);
        clear_sent();
        press(&mut r, "remember-login");
        assert!(r.state.remember_access && sent().is_empty());
        texts_fit(&r, "dialog-body", &["在本机记住此服昵称和测试码", "加密保存，下次进入此服自动连接。共用电脑请勿勾选。"]);
        press(&mut r, "submit-login");
        assert!(r.state.ticket.is_empty() && !r.state.remember_access);
        let cmd = sent();
        assert_eq!(cmd.len(), 1);
        assert_eq!(cmd[0].split('\t').count(), 4);
        assert!(cmd[0].ends_with("\t1"));
        r.update(|s, tx| {
            s.settings.label = format!("{}.{}.{}.{}:18443", "w".repeat(63), "x".repeat(63), "y".repeat(63), "z".repeat(61));
            s.event("login\t{\"rejected\":true}", tx)
        });
        frame(&mut r);
        assert!(!r.state.remember_access && r.state.ticket.is_empty() && r.state.hint.contains("未通过"));
        assert!(box_inside(el(&r, "dialog-body").rect, [0., 0., w, h]));
        let shown: String = texts_within(&r, "login-site-full").iter()
            .filter_map(|item| item.text.as_deref()).collect();
        assert_eq!(shown, r.state.settings.label);
        visible_button(&r, "submit-login", w, h);
        press(&mut r,"remember-login");
        press(&mut r,"dismiss");
        assert!(!r.state.remember_access);
        r.update(|s, tx| {
            s.event("offline\tclosed",tx);
            s.event("connection\tgateway\thub.example\thub.example\t0\thub.example,alt.example,third.example,fourth.example\t\t\t0\thub.example\t\t1", tx);
            crate::settings::open(s);
        });
        frame(&mut r);
        assert!(r.state.who.text.is_empty() && r.state.settings.remembered_access);
        assert!(box_inside(el(&r,"dialog-body").rect, [0.,0.,w,h]));
        visible_button(&r, "credential-forget", w, h);
        visible_button(&r, "site-save", w, h);
        clear_sent();
        press(&mut r, "credential-forget");
        visible_button(&r, "forget-confirm", w, h);
        press(&mut r, "forget-cancel");
        assert!(sent().is_empty());
        press(&mut r, "preset-use-1");
        assert!(r.find("credential-forget").is_none(), "the pending new address must not describe the current profile");
        press(&mut r, "preset-use-0");
        press(&mut r, "credential-forget");
        press(&mut r, "forget-confirm");
        assert_eq!(sent(), vec!["credential-forget\thub.example".to_string()]);
        r.update(|s, tx| s.event("connection\tgateway\thub.example\thub.example\t0\thub.example", tx));
        frame(&mut r);
        assert!(r.find("credential-forget").is_none());
        r.update(|s, tx| {
            s.remember_access = true;
            s.who = TextEdit::new("旧服昵称");
            s.ticket = SecretInput::new("a".repeat(24));
            s.event("connection\tjoin\t192.0.2.1:17890\t主机", tx);
            s.event("login\t{}", tx);
        });
        frame(&mut r);
        assert!(r.find("remember-login").is_none());
        assert!(r.state.ticket.is_empty() && r.state.who.text.is_empty() && !r.state.remember_access);
    }
}
