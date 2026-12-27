#![forbid(unsafe_code)]
#![cfg_attr(all(windows, not(feature = "qa")), windows_subsystem = "windows")]
mod art;
mod events;
mod backup;
mod library;
mod model;
#[cfg(feature = "qa")]
mod preview;
mod puzzles;
mod rank;
mod scroll;
mod settings;
mod shortcuts;
mod social;
#[cfg(all(test, feature = "qa"))]
mod tests;
#[cfg(all(test, feature = "qa"))]
mod tests_platform;
mod ui;
// `tests.rs` (shared with the QA suite) relies on these names coming from `use super::*`.
#[allow(unused_imports)]
use model::{Modal, Page, State};
#[allow(unused_imports)]
use rune::{App, AppSpec, Chrome, CloseResponse, Key, KeyEvent, QuitResponse, Titlebar, Tx};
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
        on_key: Some(shortcuts::key),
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
