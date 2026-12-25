use super::*;
use model::{flag, send, txt};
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
    press(&mut r, "update-no");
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
