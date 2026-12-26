//! Original vector insignia. The separate tavern backdrop belongs to this project.
use crate::model::State;
use rune::{Color, El, LineCap, Shape, TextStyle, canvas, col, el, row, text};

pub const INK: u32 = 0xfff1d2;
pub const MUTED: u32 = 0xd8bf9e;
pub const LINE: u32 = 0x855734;
pub const AMBER: u32 = 0xffd472;
pub const GOLD: u32 = 0xffdb8a;
pub const RED: u32 = 0xff9582;
pub const BG: u32 = 0x23140f;
pub const PANEL: u32 = 0x3b2116;
pub fn c(v: u32) -> Color {
    let f = |i: u32| rune::color::srgb_decode(((v >> i) & 255) as f32 / 255.);
    Color {
        r: f(16),
        g: f(8),
        b: f(0),
        a: 1.,
    }
}
pub fn t(s: impl Into<String>, size: f32, w: f32, fg: u32) -> El {
    text(s.into())
        .font(TextStyle::new(size, w))
        .color(c(fg))
        .truncate()
}
pub fn muted(s: impl Into<String>) -> El {
    t(s, 13., 450., MUTED)
}
pub fn paragraph(s: impl Into<String>, size: f32, fg: u32) -> El {
    text(s.into())
        .font(TextStyle::new(size, 480.))
        .color(c(fg))
        .w_full()
        .wrap()
}
pub fn rule() -> El {
    el().w_full().h(1.).fill(c(LINE))
}
pub fn dot(v: u32) -> El {
    el().size(7., 7.)
        .radius(4.)
        .fill(c(v))
        .shadow(0., 8., c(v).alpha(0.44))
}
pub fn fill() -> El {
    el().grow(1.)
}
pub fn bar() -> El {
    row().items_center()
}
pub fn wood(w: f32, h: f32) -> El {
    static WOOD: std::sync::LazyLock<Option<rune::Pixels>> = std::sync::LazyLock::new(|| {
        rune::image::png_rgba_bytes_srgb(include_bytes!("../assets/walnut.png"))
            .map(|(w, h, v)| rune::Pixels::from_rgba(w, h, v))
    });
    let mut panel = el().size(w, h);
    if let Some(texture) = WOOD.as_ref() {
        panel = panel
            .pixels_fit(texture, rune::SurfaceFit::Fill)
            .child(el().w_full().h_full().fill(c(0x140904).alpha(0.49)));
    }
    panel
}
pub fn panel() -> El {
    col()
        .gradient(c(0x53321e).alpha(0.92), c(0x2b160e).alpha(0.96))
        .radius(10.)
        .border(1.5, c(0x936338))
        .shadow(4., 8., c(0x140905).alpha(0.64))
}
pub fn active(x: El) -> El {
    x.role("button")
        .focusable(true)
        .hover_fill(c(0x65422c))
        .press(c(0x50331f))
}
pub fn key(label: &str, id: &str, accent: bool, f: impl Fn(&mut State) + 'static) -> El {
    let (bg, fg, h, p) = if accent {
        (AMBER, 0x3a1e09, 0xffeaa7, 0xe99d41)
    } else {
        (0x593621, INK, 0x70432a, 0x4e2b1a)
    };
    bar()
        .key(id.to_string())
        .label(label.to_string())
        .role("button")
        .focusable(true)
        .px(19.)
        .h(40.)
        .center()
        .radius(7.)
        .border(1., c(if accent { 0xffdf96 } else { 0x94633a }))
        .shadow(2., 4., c(0x1a0d08).alpha(0.42))
        .fill(c(bg))
        .hover_fill(c(h))
        .press(c(p))
        .on_press(move |s: &mut State, tx: &mut rune::Tx| {
            tx.instant();
            f(s)
        })
        .child(t(label, 14., 650., fg))
}
pub fn tab(label: &str, id: &str, selected: bool, f: impl Fn(&mut State) + 'static) -> El {
    active(
        bar()
            .key(id.to_owned())
            .label(label.to_owned())
            .h(31.)
            .px(16.)
            .radius(3.)
            .fill(c(if selected { AMBER } else { 0x4d2e1d })),
    )
    .hover_fill(c(if selected { 0xffe399 } else { 0x764729 }))
    .child(t(
        label,
        13.,
        if selected { 700. } else { 500. },
        if selected { 0x3c1d08 } else { 0xf3dcbc },
    ))
    .on_press(f)
}
pub fn glyph(symbol: &str, v: u32) -> El {
    let d = match symbol {
        "back" => "M13 4 L7 10 13 16",
        "next" => "M7 4 L13 10 7 16",
        "close" => "M4 4 L16 16 M4 16 L16 4",
        "min" => "M4 11 H16",
        "max" => "M4 4 H16 V16 H4 Z",
        "star" => "M10 2 L12.6 7 18 7.8 14 11.8 15 17.5 10 14.7 5 17.5 6 11.8 2 7.8 7.4 7 Z",
        "refresh" => "M17 9 A7 7 0 1 0 16 14 M17 4 V9 H12",
        "help" => {
            "M18 10 A8 8 0 1 0 2 10 A8 8 0 1 0 18 10 M7.6 7 Q7.9 4.9 10.1 5 Q12.8 5.1 12.7 7.6 Q12.6 9 10 10.5 V11.6 M10 14.3 V14.6"
        }
        "search" => "M14 8 A6 6 0 1 0 2 8 A6 6 0 1 0 14 8 M12.5 12.5 L18 18",
        "swords" => {
            "M3 2 L7 3 16 12 12 16 3 7 Z M12 17 L17 12 M15 15 L18 18 M11.5 6.5 L15 3 18 2 17 6 14 9 M7 17 L3 13 M5 15 L2 18"
        }
        "friends" => {
            "M12 6 A3.5 3.5 0 1 0 5 6 A3.5 3.5 0 1 0 12 6 M2 17 Q2 12 8 12 Q14 12 14 17 M15 4 Q19 7 15 9 M16 12 Q19 13 19 17"
        }
        "clock" => "M18 10 A8 8 0 1 0 2 10 A8 8 0 1 0 18 10 M10 5 V10 L14 12",
        "crown" => "M2 6 L6 10 10 3 14 10 18 6 16 15 H4 Z M5 18 H15",
        "folder" => "M2 5 H8 L10 7 H18 V16 H2 Z",
        "arrow" => "M2 10 H17 M11 4 L17 10 11 16",
        "check" => "M3 10 L8 15 17 5",
        "info" => "M18 10 A8 8 0 1 0 2 10 A8 8 0 1 0 18 10 M10 9 V14 M10 6 V6.4",
        _ => "M3 6 H17 M3 10 H17 M3 14 H17",
    };
    canvas(Shape::new().stroke_svg(d, 1.6, LineCap::Round, c(v))).size(20., 20.)
}
pub fn logo() -> El {
    canvas(
        Shape::new()
            .fill_svg(
                "M16 0L22 11L32 18L22 25L16 36L10 25L0 18L10 11Z",
                c(0x9c5722),
            )
            .fill_svg(
                "M16 1L22 12L31 17L21 24L16 34L10 24L1 17L10 12Z",
                c(0xffd67b),
            )
            .fill_svg(
                "M16 5L20 14L27 18L20 22L16 30L12 22L5 18L12 14Z",
                c(0x154a91),
            )
            .fill_svg("M16 7L16 19L7 18L13 15Z", c(0x87ebff))
            .fill_svg("M16 7L20 15L25 18L16 19Z", c(0x3f9efa))
            .fill_svg("M16 12L20 18L16 23L12 18Z", c(0xf8fff9)),
    )
    .size(32., 36.)
}
pub fn medal(n: i64) -> (u32, u32, u32) {
    match n {
        1 => (0xffde8d, 0x9b6729, 0x3e2b21),
        2 => (0xdceaff, 0x7187ac, 0x263655),
        _ => (0xffb58c, 0xad624b, 0x4c302c),
    }
}
fn poly(g: Shape, pts: &[(f32, f32)], x: f32, y: f32, scale: f32, v: Color) -> Shape {
    g.fill(
        pts.iter()
            .map(|a| [x + a.0 * scale, y + a.1 * scale])
            .collect::<Vec<_>>(),
        v,
    )
}
fn circle_path(x: f32, y: f32, r: f32) -> String {
    format!(
        "M {} {} a {r} {r} 0 1 0 {} 0 a {r} {r} 0 1 0 {} 0",
        x - r,
        y,
        r * 2.,
        -r * 2.
    )
}
fn emblem(mut g: Shape, x: f32, y: f32, scale: f32, colors: (u32, u32, u32)) -> Shape {
    let (v1, v2, v3) = colors;
    let (hi, mid, low) = (c(v1), c(v2), c(v3));
    for dir in [-1., 1.] {
        for i in 0..3 {
            let b = i as f32;
            let layer = if i == 0 {
                hi
            } else if i == 1 {
                mid
            } else {
                low
            };
            g = poly(
                g,
                &[
                    (dir * 29., -25. + b * 17.),
                    (dir * (112. - b * 13.), -55. + b * 24.),
                    (dir * (93. - b * 13.), -26. + b * 21.),
                    (dir * 34., -1. + b * 16.),
                ],
                x,
                y,
                scale,
                layer,
            );
            g = poly(
                g,
                &[
                    (dir * 33., -15. + b * 16.),
                    (dir * (99. - b * 12.), -40. + b * 23.),
                    (dir * 35., -5. + b * 16.),
                ],
                x,
                y,
                scale,
                low,
            );
        }
    }
    let outer = [
        (0., -87.),
        (55., -31.),
        (44., 33.),
        (0., 82.),
        (-44., 33.),
        (-55., -31.),
    ];
    g = poly(g, &outer, x, y, scale, hi);
    g = poly(g, &outer, x, y, scale * 0.92, low);
    for j in -1..=1 {
        if j == 0 {
            continue;
        }
        let d = j as f32;
        g = poly(
            g,
            &[
                (0., -69.),
                (d * 46., -27.),
                (d * 36., 24.),
                (0., 59.),
                (d * 23., 0.),
            ],
            x,
            y,
            scale,
            if j == 1 { mid } else { hi },
        );
        g = poly(
            g,
            &[(0., -44.), (d * 28., -9.), (0., 41.), (0., 0.)],
            x,
            y,
            scale,
            if j == 1 { hi } else { mid },
        );
        g = poly(
            g,
            &[(0., -67.), (d * 32., -22.), (0., -42.)],
            x,
            y,
            scale,
            c(0xffffff).alpha(0.62),
        );
        g = poly(
            g,
            &[(0., 0.), (d * 28., -9.), (0., 41.)],
            x,
            y,
            scale,
            if j == 1 { mid } else { low },
        );
    }
    g = poly(
        g,
        &[
            (0., -26.),
            (4., -5.),
            (18., -2.),
            (4., 1.),
            (0., 19.),
            (-4., 1.),
            (-18., -2.),
            (-4., -5.),
        ],
        x,
        y,
        scale,
        c(0xf7feff),
    );
    g
}
/// The ranked ladder shows MMR, never a star balance. Medals still mark the three podium places;
/// everyone else gets the cool steel crest beside their live rating.
pub fn mmr_badge(rating: i64, rank: i64) -> El {
    let colors = if rank <= 3 {
        medal(rank)
    } else {
        (0x85dffc, 0x439ac0, 0x15305c)
    };
    bar()
        .gap(4.)
        .child(canvas(emblem(Shape::new(), 22., 19., 0.193, colors)).size(44., 38.))
        .child(t(rating.to_string(), 16., 720., GOLD))
}
pub fn engraving(width: f32, height: f32) -> El {
    let mut g = Shape::new();
    let scale = (height / 306.).min(width / 408.);
    let (x, y) = (width * 0.53, height * 0.5);
    for side in [-1., 1.] {
        for i in 0..7 {
            let v = i as f32;
            g = poly(
                g,
                &[
                    (0., 110.),
                    ((98. + 45. * v) * side, -190.),
                    ((139. + 45. * v) * side, -190.),
                    (0., 130.),
                ],
                x,
                y,
                scale,
                c(0x29c9fe).alpha(0.055 - v * 0.006),
            );
        }
    }
    for (r, a) in [(127., 0.14), (122., 0.24), (105., 0.28), (81., 0.33)] {
        g = g.stroke_svg(
            &circle_path(x, y, r * scale),
            1.,
            LineCap::Round,
            c(AMBER).alpha(a),
        );
    }
    for i in 0..80 {
        let theta = i as f32 * std::f32::consts::TAU / 80.;
        let d = if i % 5 == 0 { 8. } else { 2. };
        let (u, v) = theta.sin_cos();
        g = poly(
            g,
            &[
                (u * 112., v * 112.),
                (u * (112. + d) - v * 1.4, v * (112. + d) + u * 1.4),
                (u * (112. + d) + v * 1.4, v * (112. + d) - u * 1.4),
            ],
            x,
            y,
            scale,
            c(AMBER).alpha(0.54),
        );
    }
    for i in 0..50 {
        let px = ((i * 377 + 7) % 503) as f32 / 503. * width;
        let py = ((i * 139 + 28) % 293) as f32 / 293. * height;
        g = poly(
            g,
            &[
                (0., -3.),
                (1., -1.),
                (3., 0.),
                (1., 1.),
                (0., 3.),
                (-1., 1.),
                (-3., 0.),
                (-1., -1.),
            ],
            px,
            py,
            if i % 5 == 0 { 1.1 } else { 0.48 },
            c(0xacfcff).alpha(0.44),
        );
    }
    canvas(emblem(
        g,
        x,
        y,
        scale * 1.14,
        (0x9affff, 0x26b8ca, 0x123a62),
    ))
    .size(width, height)
}
pub fn sigil(name: &str, sz: f32) -> El {
    let n = name
        .chars()
        .fold(0u32, |a, b| a.wrapping_mul(33).wrapping_add(b as u32)) as usize;
    let color = [
        0x407c9b, 0x775499, 0x227e82, 0x954d62, 0xb97745, 0x4b5ea1, 0x488873,
    ][n % 7];
    el().size(sz, sz)
        .radius(sz / 2.)
        .center()
        .gradient(c(color), c(0x182234))
        .border(1., c(0xedfbff).alpha(0.28))
        .child(t(
            name.chars().next().unwrap_or('·').to_string(),
            sz * 0.42,
            650.,
            0xffffff,
        ))
}
pub fn podium_art(w: f32, h: f32, n: i64) -> El {
    let (a, b, _) = medal(n);
    let mut g = Shape::new();
    let k = w / 380.;
    let x = w * 0.5;
    let y = if n == 1 { h * 0.28 } else { h * 0.33 };
    let inset = 0.105 * w;
    let lip = y + 47.;
    g = g.fill(
        vec![[0., lip], [inset, y + 4.], [w - inset, y + 4.], [w, lip]],
        c(a).alpha(0.35),
    );
    g = g.fill(
        vec![[0., lip], [w, lip], [w, lip + 2.], [0., lip + 2.]],
        c(a).alpha(0.75),
    );
    for i in 0..5 {
        let f = i as f32;
        g = g.fill(
            vec![
                [x - 18., lip],
                [w * 0.1 + f * w * 0.16, 0.],
                [w * 0.2 + f * w * 0.16, 0.],
                [x + 18., lip],
            ],
            c(a).alpha(0.035),
        );
    }
    g = poly(
        g,
        &[
            (-25., -10.),
            (-11., -3.),
            (0., -23.),
            (11., -3.),
            (25., -10.),
            (18., 8.),
            (-18., 8.),
        ],
        x,
        y - 35.,
        k.min(1.1),
        c(a),
    );
    g = poly(
        g,
        &[(-18., 11.), (18., 11.), (16., 15.), (-16., 15.)],
        x,
        y - 35.,
        k.min(1.1),
        c(b),
    );
    canvas(g).size(w, h)
}
