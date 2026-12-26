//! One persistent scrollbar language for every scrollable surface.
//!
//! The tavern palette is deliberately warm: a dark walnut channel with a fine brass separator
//! and a polished brass pill. Rune's scroll-bar component owns the interaction (wheel pass-through,
//! thumb dragging, track paging and keyboard/accessibility behaviour); this module only supplies
//! the visual tokens and reserves a narrow gutter so content never sits under the overlay track.

use crate::art::*;
use rune::El;
use rune_kit_core::{ScrollBar, ScrollBarStyle};

/// Persistent, dark-theme scrollbar styling.
///
/// `always_visible` keeps the bar on screen whenever the viewport actually overflows: the rest of
/// the platform is a long-lived, game-like surface, so a bar that only appears while the wheel is
/// moving feels like missing chrome. A fitting viewport still shows no bar.
pub fn style() -> ScrollBarStyle {
    ScrollBarStyle::neutral(true)
        .inside()
        .always_visible()
        .width(7.)
        .hover_width(10.)
        .min_thumb(36.)
        .track_inset(4.)
        .thumb(c(0xd2a361))
        .thumb_hover(c(0xffdf92))
        .thumb_press(c(0xffc45c))
        .track(c(0x24130d))
        .track_hover(c(0x2f1b11))
        .track_border(1., c(0x6f4a2d))
}

/// Wrap a vertical scroll viewport with the shared scrollbar. The 16-point end padding is inside
/// the viewport so rows keep clear of the overlay channel; the wrapper inherits the viewport's
/// key, size and flex placement.
pub fn attach(viewport: El) -> El {
    viewport.pr(16.).scroll_bar_styled(style())
}
