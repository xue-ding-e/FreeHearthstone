#![forbid(unsafe_code)]
#![cfg_attr(all(windows, not(feature = "qa")), windows_subsystem = "windows")]
mod art;
mod backup;
mod library;
mod model;
#[cfg(feature = "qa")]
mod preview;
mod puzzles;
mod rank;
mod settings;
mod social;
#[cfg(all(test, feature = "qa"))]
mod tests;
mod ui;
use model::{Modal, Page, State};
use rune::{App, AppSpec, Chrome, CloseResponse, Key, KeyEvent, QuitResponse, Titlebar, Tx};
fn key(s: &mut State, event: &KeyEvent, _tx: &mut Tx) -> bool {
    if event.key == Key::Escape {
        if s.modal == Modal::Update {
            model::send("confirm\tno");
        }
        if s.modal == Modal::Backup {
            s.backup.close();
        }
        if s.modal == Modal::Login {
            s.ticket.clear_and_hide();
        }
        s.modal = Modal::None;
        s.season_menu = false;
        s.last_info.clear();
        return true;
    }
    if event.key == Key::Enter && s.modal == Modal::Login {
        s.login();
        return true;
    }
    if event.key == Key::Enter && s.modal == Modal::None && s.page == Page::Friends {
        model::send("refresh");
        return true;
    }
    false
}
fn closing(s: &mut State, tx: &mut Tx) -> bool {
    if s.busy || s.live {
        tx.minimize();
        true
    } else {
        false
    }
}
fn main() {
    let spec = AppSpec::<State> {
        min_size: Some((1060., 684.)),
        families: (
            "Microsoft YaHei UI, Segoe UI, Microsoft YaHei, Arial",
            "Consolas",
        ),
        setup: Some(model::setup),
        poll: Some(model::poll),
        on_key: Some(key),
        #[cfg(feature = "qa")]
        scenes: preview::SCENES,
        ..AppSpec::new(
            "FreeHearthstone · 对战平台",
            (1360., 838.),
            State::default,
            ui::view,
        )
    };
    App::new(spec)
        .titlebar(Titlebar::new(58.).controls(false))
        .chrome(Chrome {
            full_size_content: true,
            traffic_lights: None,
            drag_regions: true,
        })
        .font_smoothing(rune::FontSmoothing::ClearType)
        .on_close_request(|s, tx| {
            if closing(s, tx) {
                CloseResponse::Defer
            } else {
                CloseResponse::Close
            }
        })
        .on_quit_request(|s, tx| {
            if closing(s, tx) {
                QuitResponse::Defer
            } else {
                QuitResponse::Quit
            }
        })
        .run();
}
