use crate::art::*;
use crate::model::*;
use rune::{Cx, El, TextStyle, Tx, col, el, row, secret_input, text_input};

fn navigation(s: &State, width: f32) -> El {
    let small = width < 1200.;
    let mut navbar = bar()
        .w_full()
        .h(58.)
        .px(if small { 12. } else { 20. })
        .fill(c(0x29160e));
    if !s.events.isolated {
        for (id, arrow, enabled) in [
            ("back", "back", !s.back.is_empty()),
            ("forward", "next", !s.forward.is_empty()),
        ] {
            navbar = navbar.child(
                active(
                    el().key(id)
                        .label(if id == "back" { "后退" } else { "前进" })
                        .size(30., 32.)
                        .center()
                        .radius(5.),
                )
                .child(glyph(arrow, if enabled { INK } else { 0x84634a }))
                .on_press(move |s: &mut State, tx: &mut Tx| {
                    tx.instant();
                    if id == "back" {
                        s.go_back()
                    } else {
                        s.go_next()
                    }
                }),
            );
        }
        navbar = navbar
            .child(
                bar().gap(10.).px(12.).window_drag().child(logo()).child(
                    col()
                        .gap(0.)
                        .child(t(
                            "FreeHearthstone",
                            if small { 15. } else { 18. },
                            810.,
                            GOLD,
                        ))
                        .child(t("对 战 平 台", 10., 650., 0xdab787)),
                ),
            )
            .child(el().grow(1.).h_full().window_drag());
        for page in Page::ALL.into_iter().chain([Page::Events]) {
            let selected = page == s.page;
            let w = if small { 51. } else { 65. };
            let mut cell = el()
                .key(format!("nav-{}", page.name()))
                .label(page.name())
                .role("tab")
                .size(w, 58.)
                .focusable(true)
                .center()
                .hover_fill(c(0x55321d))
                .on_press(move |s: &mut State, tx: &mut Tx| {
                    tx.instant();
                    s.jump(page)
                });
            if selected {
                cell = cell.gradient(c(0x472518), c(0x744222)).child(
                    el().absolute(7., 55.)
                        .size(w - 14., 3.)
                        .fill(c(AMBER))
                        .shadow(0., 9., c(AMBER).alpha(0.65)),
                );
            }
            navbar = navbar.child(cell.child(t(
                page.name(),
                18.,
                if selected { 750. } else { 480. },
                if selected { AMBER } else { 0xebcda1 },
            )));
        }
        navbar = navbar.child(el().grow(1.).h_full().window_drag());
        let fg = if s.online() {
            AMBER
        } else if s.live || s.busy {
            GOLD
        } else {
            MUTED
        };
        navbar = navbar.child(
            active(bar().gap(8.).h(32.).px(11.).radius(4.).key("account"))
                .child(dot(fg))
                .child(t(
                    if s.online() && !s.me().is_empty() {
                        s.me().chars().take(7).collect::<String>()
                    } else {
                        s.running_label().to_string()
                    },
                    13.,
                    600.,
                    fg,
                ))
                .on_press(|s: &mut State| {
                    if s.pending_login {
                        s.modal = Modal::Login
                    } else {
                        s.jump(Page::Friends)
                    }
                }),
        );
    } else {
        navbar = navbar
            .child(logo())
            .child(t("FreeHearthstone   /   线下裁判台", 19., 760., GOLD))
            .child(el().grow(1.).h_full().window_drag())
            .child(muted("离线模式     "));
    }
    for id in ["help", "min", "max", "close"] {
        if id == "help" && s.events.isolated {
            continue;
        }
        navbar = navbar.child(
            el().size(if small { 32. } else { 39. }, 40.)
                .center()
                .role("button")
                .key(id)
                .label(match id {
                    "help" => "帮助",
                    "min" => "最小化",
                    "max" => "最大化",
                    _ => "关闭",
                })
                .radius(3.)
                .hover_fill(c(if id == "close" { 0xb53346 } else { 0x553927 }))
                .child(glyph(id, 0xe9c89d))
                .on_press(move |s: &mut State, tx: &mut Tx| match id {
                    "help" => s.modal = Modal::Help,
                    "min" => tx.minimize(),
                    "max" => tx.toggle_maximized(),
                    _ => {
                        if !crate::closing(s, tx) {
                            tx.close_window()
                        }
                    }
                }),
        );
    }
    navbar
}

pub fn section(label: &str, over: &str) -> El {
    bar()
        .gap(11.)
        .child(el().size(3., 18.).fill(c(AMBER)))
        .child(t(label, 18., 720., INK))
        .child(t(over, 11., 660., 0xc8ac84))
}
pub fn side_heading(k: &str, title: &str) -> El {
    bar()
        .gap(8.)
        .child(glyph(k, AMBER))
        .child(t(title, 16., 660., INK))
}
pub fn big_button(s: &State, w: f32) -> El {
    big_button_labeled(s, w, None)
}
fn big_button_as(s: &State, w: f32, label: &'static str) -> El {
    big_button_labeled(s, w, Some(label))
}
fn big_button_labeled(s: &State, w: f32, forced: Option<&'static str>) -> El {
    let label = if s.busy {
        "正在准备"
    } else if let Some(label) = forced {
        label
    } else if s.assistant_gone {
        "重新关联"
    } else if s.pending_login {
        "确认连接"
    } else if s.reconnect {
        "重新连接"
    } else if s.live {
        "返回游戏"
    } else if s.settings.kind == "host" {
        "开启主机"
    } else if s.settings.kind == "join" {
        "加入主机"
    } else if s.installed {
        "进入游戏"
    } else {
        "准备并进入游戏"
    };
    bar()
        .key("launch")
        .label(label)
        .role("button")
        .focusable(true)
        .w(w)
        .h(48.)
        .gap(17.)
        .center()
        .radius(10.)
        .border(2., c(0xffe89a))
        .shadow(4., 5., c(0x140702).alpha(0.90))
        .linear_gradient(
            1.57,
            [(0., c(0xffda72)), (0.5, c(0xffbd43)), (1., c(0xc47421))],
        )
        .hover_fill(c(if s.busy { 0xb59151 } else { 0xffdc76 }))
        .press(c(0xce7c27))
        .on_press(|s: &mut State, tx: &mut Tx| {
            let hide = s.live && !s.pending_login && !s.reconnect && !s.assistant_gone && !s.busy;
            tx.instant();
            s.launch(false);
            if hide {
                tx.minimize()
            }
        })
        .child(t(label, 17., 760., 0x39200a))
        .child(glyph("arrow", 0x56300d))
}
fn hero(s: &State, w: f32, h: f32) -> El {
    let compact = w < 735.;
    let tight = h < 250.;
    let margin = if compact { 24. } else { 37. };

    let flags = if s.in_game() {
        mode_name(txt(&s.desk, "mode"))
    } else {
        "双人对战"
    };
    let title = match s.stage() {
        "playing" => "对战进行中",
        "finished" => "本局已结束",
        "ready" => "棋盘已就绪",
        "waiting" => "准备对局",
        _ if s.pending_login => "游戏已就绪",
        _ if !s.live && s.settings.kind == "host" => "主机对战",
        _ if !s.live && s.settings.kind == "join" => "加入好友",
        _ if !s.online() && s.settings.kind == "offline" => "离线游玩",
        _ if !s.live && s.settings.kind == "gateway" => "对战服联机",
        _ => "好友约战",
    };
    let detail = if s.in_game() {
        format!(
            "{}    /    {} 回合",
            txt(&s.desk, "opponent"),
            num(&s.desk, "turn")
        )
    } else if s.online() {
        "游戏主页按 F6，选套牌并邀请好友。".into()
    } else if s.local_game && !s.live {
        "检测到其他游戏实例，启动前请正常退出。".into()
    } else if matches!(s.settings.kind.as_str(), "host" | "join") {
        "与好友直接连接，无需登录对战服。".into()
    } else if s.settings.kind == "offline" {
        if !s.installed && s.source.is_empty() {
            "首次使用，请先选择本机原版炉石目录。".into()
        } else if !s.installed {
            "不连服务器，使用本机收藏与存档；首次准备后即可开局。".into()
        } else {
            "不连服务器，使用本机收藏与存档。".into()
        }
    } else if s.settings.kind == "gateway" && !s.live {
        if !s.installed && s.source.is_empty() {
            "联机或离线均可；先选择本机原版炉石目录。".into()
        } else if !s.installed {
            "联机或离线均可，首次准备后即可开局。".into()
        } else {
            "联机或离线均可，随时可在下方切换游玩方式。".into()
        }
    } else {
        "选择模式和套牌，邀请好友同场对战。".into()
    };
    let label_y = if tight { 22. } else { 27. };
    let title_y = if tight { 50. } else { 58. };
    let detail_y = if tight { 108. } else { 126. };
    let buttons_y = h - if tight { 72. } else { 78. };
    let mut banner = el()
        .size(w, h)
        .clip_soft(0.)
        .radius(12.)
        .fill(c(0x32190d))
        .border(2., c(0xab7541))
        .shadow(5., 14., c(0x0d0604).alpha(0.55));
    static TAVERN: std::sync::LazyLock<Option<rune::Pixels>> = std::sync::LazyLock::new(|| {
        rune::image::png_rgba_bytes_srgb(include_bytes!("../assets/tavern.png"))
            .map(|(w, h, v)| rune::Pixels::from_rgba(w, h, v))
    });
    if let Some(art) = TAVERN.as_ref() {
        banner = banner.child(
            el().absolute(2., 2.)
                .size(w - 4., h - 4.)
                .radius(10.)
                .pixels_fit(art, rune::SurfaceFit::Fill),
        );
    }
    banner = banner
        .child(
            el().absolute(2., 2.)
                .size(w - 4., h - 4.)
                .radius(10.)
                .linear_gradient(
                    0.,
                    [
                        (0., c(0x160a04).alpha(0.62)),
                        (0.31, c(0x1d0d06).alpha(0.46)),
                        (0.67, c(0x1d0d06).alpha(0.0)),
                    ],
                ),
        )
        .child(
            bar()
                .absolute(margin, label_y)
                .gap(10.)
                .child(el().size(25., 2.).fill(c(AMBER)))
                .child(t("旅店大厅", 14., 750., GOLD))
                .child(
                    t(
                        if s.live {
                            flags
                        } else {
                            s.settings.label.as_str()
                        },
                        13.,
                        550.,
                        0xf2d8b0,
                    )
                    .max_w(225.),
                ),
        )
        .child(t(title, if compact { 36. } else { 44. }, 760., INK).absolute(margin, title_y))
        .child(
            t(detail, if compact { 14. } else { 15. }, 450., 0xffe2b2)
                .absolute(margin, detail_y),
        );
    let mut buttons = bar()
        .absolute(margin, buttons_y)
        .gap(14.)
        .child(big_button(s, if compact { 174. } else { 192. }));
    buttons = buttons.child(if s.live {
        key("选择模式", "to-play", false, |s| s.jump(Page::Play)).h(48.)
    } else {
        key("连接方式", "to-play", false, crate::settings::open).h(48.)
    });
    if s.settings.guest_ready {
        buttons = buttons.child(key("复制邀请", "guest-hero", true, |_| send("peer-copy")).h(48.));
    }
    banner = banner.child(buttons);
    banner
}
fn profile(s: &State, w: f32, h: f32) -> El {
    let name = if !s.me().is_empty() {
        s.me()
    } else {
        "本机玩家"
    };
    let label = if s.online() {
        format!(
            "{}   ·   #{}",
            s.running_label(),
            txt(&s.desk, "number")
                .chars()
                .rev()
                .take(6)
                .collect::<String>()
                .chars()
                .rev()
                .collect::<String>()
        )
    } else {
        s.running_label().to_owned()
    };
    let mut cell = panel()
        .size(w, h)
        .padding(22.)
        .child(
            bar().gap(14.).child(sigil(name, 50.)).child(
                col()
                    .gap(5.)
                    .grow(1.)
                    .min_w(0.)
                    .child(t(name, 19., 680., INK))
                    .child(
                        bar()
                            .gap(7.)
                            .child(dot(if s.online() { AMBER } else { MUTED }))
                            .child(muted(label)),
                    ),
            ),
        )
        .child(el().h(18.))
        .child(rule())
        .child(el().h(14.));
    let total: i64 = arr(&s.summary, "ranks")
        .iter()
        .filter(|x| flag(x, "self"))
        .map(games)
        .sum();
    let wins: i64 = arr(&s.summary, "ranks")
        .iter()
        .filter(|x| flag(x, "self"))
        .map(|x| num(x, "wins"))
        .sum();
    let mut numbers = bar().w_full().justify_between();
    for (value, key) in [
        (
            if total > 0 {
                total.to_string()
            } else {
                "—".into()
            },
            "对局",
        ),
        (
            if total > 0 {
                format!("{:.1}%", wins as f32 / total as f32 * 100.)
            } else {
                "—".into()
            },
            "胜率",
        ),
        (
            if total > 0 {
                wins.to_string()
            } else {
                "—".into()
            },
            "胜场",
        ),
    ] {
        numbers = numbers.child(
            col()
                .gap(4.)
                .child(t(value, 23., 730., INK))
                .child(muted(key)),
        );
    }
    if s.summary == rune::rune_json::Value::Null && !s.live {
        numbers = col()
            .gap(10.)
            .w_full()
            .child(
                bar()
                    .w_full()
                    .justify_between()
                    .child(muted("游戏副本"))
                    .child(t(
                        if s.installed {
                            "已检测到"
                        } else if s.source.is_empty() {
                            "待选择目录"
                        } else {
                            "待准备"
                        },
                        14.,
                        610.,
                        AMBER,
                    )),
            )
            .child(
                bar()
                    .w_full()
                    .justify_between()
                    .child(muted("副本盘空间"))
                    .child(t(
                        if s.free < 0 {
                            "待检查".into()
                        } else {
                            format!("{} GiB", s.free)
                        },
                        14.,
                        580.,
                        INK,
                    )),
            );
    }
    cell = cell.child(numbers).child(fill()).child(
        active(
            bar()
                .key("open-data")
                .h(36.)
                .w_full()
                .justify_between()
                .px(11.)
                .fill(c(0x53341e))
                .radius(3.),
        )
        .child(t("查看个人战绩", 14., 580., 0xcde3f7))
        .child(glyph("next", 0xd5bca2))
        .on_press(|s: &mut State| s.jump(Page::Data)),
    );
    cell
}
fn current_badge() -> El {
    bar()
        .h(18.)
        .px(6.)
        .radius(9.)
        .center()
        .fill(c(AMBER))
        .child(t("当前", 10.5, 700., 0x3a1e09))
}

fn playstyle_option(s: &State, mode: &str, title: &str, desc: String, opt_h: f32, px: f32) -> El {
    let current = s.settings.kind == mode;
    let press = mode.to_string();
    let mut head = bar()
        .w_full()
        .gap(7.)
        .child(t(
            title,
            15.,
            if current { 720. } else { 650. },
            if current { AMBER } else { INK },
        ));
    if current {
        head = head.child(current_badge());
    }
    active(
        bar()
            .key(format!("playstyle-{mode}"))
            .label(format!("{title}，{desc}"))
            .h(opt_h)
            .px(px)
            .radius(8.)
            .fill(c(if current { 0x6a3c1f } else { 0x2c1a11 }))
            .border(
                if current { 1.5 } else { 1. },
                c(if current { 0xffd472 } else { 0x7c5636 }),
            ),
    )
    .hover_fill(c(if current { 0x774522 } else { 0x3f2517 }))
    .press(c(0x55301a))
    .on_press(move |s: &mut State| crate::settings::pick_mode(s, &press))
    .grow(1.)
    .min_w(0.)
    .gap(9.)
    .child(
        col()
            .grow(1.)
            .min_w(0.)
            .gap(3.)
            .child(head)
            .child(t(
                desc,
                12.,
                if current { 520. } else { 460. },
                if current { 0xffe6bd } else { 0xd4b896 },
            )),
    )
}

/// The home "play style" strip: one row of four direct choices. Highlighting follows the
/// launcher's saved `connection` state; clicks only send protocol messages (or open the
/// connection dialog for host/join and for editing the current gateway).
fn playstyle(s: &State, w: f32) -> El {
    let dense = w < 1200.;
    let locked = s.live || s.busy;
    let opts = &s.settings;
    let kind = opts.kind.as_str();
    let gateway_desc = if kind == "gateway" {
        let server = if !opts.address.is_empty() {
            opts.address.as_str()
        } else {
            opts.label.as_str()
        };
        if !server.is_empty() && server != "离线" {
            format!("服务器 · {server}")
        } else if let Some(preset) = opts.presets.first() {
            format!("服务器 · {preset}")
        } else {
            "尚未设置服务器".into()
        }
    } else if let Some(preset) = opts.presets.first() {
        format!("点击连接 · {preset}")
    } else {
        "填写服务器地址后联机".into()
    };
    let hint = if s.busy {
        "准备中 · 暂不能切换"
    } else if s.live {
        "运行中 · 退出后可切换"
    } else {
        "点选切换 · 离线可玩"
    };
    let (opt_h, px, label_w, gap, py) = if dense {
        (54., 11., 124., 8., 11.)
    } else {
        (58., 14., 136., 10., 12.)
    };
    let mut cards = bar().grow(1.).gap(gap);
    for (mode, title, desc) in [
        ("gateway", "对战服联机", gateway_desc),
        ("offline", "离线游玩", "不连服务器 · 本机收藏与存档".into()),
        ("host", "做主机直连", "与好友直连 · 无需对战服".into()),
        ("join", "加入主机", "填写好友地址和端口加入".into()),
    ] {
        cards = cards.child(playstyle_option(s, mode, title, desc, opt_h, px));
    }
    panel()
        .key("playstyle")
        .w_full()
        .h(opt_h + py * 2.)
        .px(14.)
        .py(py)
        .child(
            bar()
                .w_full()
                .h(opt_h)
                .gap(gap)
                .child(
                    col()
                        .w(label_w)
                        .gap(3.)
                        .child(t("游玩方式", 17., 720., INK))
                        .child(t(
                            hint,
                            11.5,
                            520.,
                            if locked { GOLD } else { 0xdcc3a2 },
                        )),
                )
                .child(cards),
        )
}

/// Read-only path box used by the preparation dialog and tools: long paths stay on one line
/// and are elided inside the box instead of stretching the card.
fn path_box(text: String, placeholder: bool, height: f32, scope: &'static str) -> El {
    let line = bar()
        .w_full()
        .min_w(0.)
        .h(height)
        .px(11.)
        .gap(8.)
        .radius(5.)
        .fill(c(0x281710))
        .border(1., c(if placeholder { 0x6b4a34 } else { 0x8a5c37 }))
        .child(glyph(
            if placeholder { "info" } else { "folder" },
            if placeholder { MUTED } else { AMBER },
        ))
        .child(
            t(
                text,
                13.5,
                if placeholder { 470. } else { 530. },
                if placeholder { 0xc9b094 } else { 0xffe9c9 },
            )
            .grow(1.)
            .min_w(0.),
        );
    if placeholder {
        return line;
    }
    let command = move |action: &'static str| move |_: &mut State| {
        // The launcher resolves the selected directory. Do not send an elided
        // path from the label or accept arbitrary Explorer arguments.
        send(&format!("location\t{scope}\t{action}"));
    };
    line.child(key("复制路径", &format!("{scope}-copy-path"), false, command("copy")).h(27.).px(9.))
        .child(key("打开文件夹", &format!("{scope}-open-folder"), false, command("open")).h(27.).px(9.))
}

fn lock_notice(s: &mut State) -> bool {
    if s.busy || s.live {
        s.notice("正在准备或游戏运行中，暂不能更改位置或来源。");
        true
    } else {
        false
    }
}

/// First-run preparation dialog. Nothing here writes files: choosing a folder or location
/// only sends UI commands, and the launcher answers with `config`/`info` events that update
/// the paths shown in place. Confirming closes the dialog before `busy` starts.
fn prepare_modal(mut body: El, s: &State) -> El {
    let locked = s.busy || s.live;
    let free_text = if s.free < 0 {
        "待检查".to_string()
    } else {
        format!("{} GiB", s.free)
    };
    let free_low = s.free >= 0 && s.free < 15;
    let source_text = if s.source.is_empty() {
        "尚未选择原版游戏目录".to_string()
    } else {
        s.source.clone()
    };
    let location_text = if s.copy_root.is_empty() {
        "将由默认位置准备（可点「更改位置…」自选）".to_string()
    } else {
        s.copy_root.clone()
    };
    body = body
        .child(paragraph(
            "会把本机原版炉石复制成一份独立游戏副本（约 13 GB），逐文件复制并校验哈希，再安装离线组件。原版游戏只读，不会被改动或备份；存档单独保存。完成后自动进入游戏。",
            14.,
            INK,
        ))
        .child(rule())
        .child(
            col()
                .w_full()
                .gap(6.)
                .child(
                    bar()
                        .w_full()
                        .gap(8.)
                        .child(t("原版游戏目录", 13., 650., GOLD))
                        .child(fill())
                        .child(t("只读 · 不会被修改", 12., 500., MUTED)),
                )
                .child(path_box(source_text, s.source.is_empty(), 39., "source"))
                .child(
                    bar()
                        .gap(8.)
                        .child(
                            key("选择目录", "prepare-folder", false, |s| {
                                if !lock_notice(s) {
                                    send("folder")
                                }
                            })
                            .h(36.)
                            .px(15.),
                        )
                        .child(
                            key("选 EXE", "prepare-exe", false, |s| {
                                if !lock_notice(s) {
                                    send("browse")
                                }
                            })
                            .h(36.)
                            .px(15.),
                        ),
                ),
        )
        .child(
            col()
                .w_full()
                .gap(6.)
                .child(
                    bar()
                        .w_full()
                        .gap(8.)
                        .child(t("独立副本位置", 13., 650., GOLD))
                        .child(fill())
                        .child(t(
                            if s.copy_custom {
                                "自定义位置"
                            } else {
                                "默认位置"
                            },
                            12.,
                            600.,
                            if s.copy_custom { AMBER } else { MUTED },
                        )),
                )
                .child(path_box(location_text, s.copy_root.is_empty(), 39., "copy"))
                .child({
                    let mut row = bar().gap(8.).child(
                        key("更改位置…", "prepare-location", false, |s| {
                            if !lock_notice(s) {
                                send("copy-location")
                            }
                        })
                        .h(36.)
                        .px(15.),
                    );
                    if s.copy_custom {
                        row = row.child(
                            key("恢复默认位置", "prepare-reset", false, |s| {
                                if !lock_notice(s) {
                                    send("copy-location-reset")
                                }
                            })
                            .h(36.)
                            .px(15.),
                        );
                    }
                    row
                })
                .child(
                    bar()
                        .w_full()
                        .gap(7.)
                        .child(t(
                            format!("副本盘可用空间  {free_text}"),
                            13.,
                            600.,
                            if free_low { GOLD } else { INK },
                        ))
                        .child(t(
                            if free_low {
                                "空间可能不足，建议更改位置或清理磁盘"
                            } else {
                                "首次准备约需 13 GB，建议预留 15 GiB"
                            },
                            12.,
                            500.,
                            if free_low { GOLD } else { MUTED },
                        )),
                )
                .child(t(
                    "空间不足或想放到其他盘时可点「更改位置…」；请选择本地 NTFS 磁盘上的纯英文路径。",
                    12.,
                    480.,
                    0xd4b896,
                )),
        );
    if !s.last_info.is_empty() {
        body = body.child(
            col()
                .w_full()
                .px(11.)
                .py(8.)
                .gap(4.)
                .radius(5.)
                .fill(c(0x4a2d1a))
                .border(1., c(0x9c6c43))
                .child(
                    bar()
                        .gap(7.)
                        .child(glyph("info", GOLD))
                        .child(t("本机提示", 12., 650., GOLD)),
                )
                .child(paragraph(&s.last_info, 13., INK)),
        );
    }
    if locked {
        body = body.child(t(
            "正在准备或游戏运行中，暂不能更改位置或来源。",
            12.,
            520.,
            GOLD,
        ));
    }
    body.child(rule()).child(
        bar()
            .w_full()
            .gap(10.)
            .child(fill())
            .child(
                key("取消", "prepare-cancel", false, |s| {
                    s.modal = Modal::None
                })
                .h(42.),
            )
            .child(
                key("开始准备并进入游戏", "prepare-start", true, |s| {
                    if s.busy || s.live {
                        s.notice("正在准备或游戏运行中，暂不能开始新的准备。");
                        return;
                    }
                    s.confirm_prepare();
                })
                .h(42.)
                .px(22.),
            ),
    )
}

fn home(s: &State, w: f32, h: f32) -> El {
    let margin = if w < 1200. { 28. } else { 42. };
    // 1060×684 leaves 587 points for the page body: tighten padding and card gaps so the hero,
    // the play-style strip and three recent rows still fit without clipping.
    let dense = h < 640.;
    let right = (w * 0.249).clamp(278., 363.);
    let left = w - margin * 2. - right - 18.;
    let (py, gap) = if dense { (12., 12.) } else { (24., 18.) };
    let inner = h - py * 2.;
    let banner = if dense {
        228.
    } else {
        (inner * 0.385).clamp(268., 318.)
    };
    let mode_h = if dense { 76. } else { 82. };
    let rest = inner - banner - mode_h - gap * 2.;
    let (pad, head_gap) = if dense { (14., 8.) } else { (22., 14.) };
    let mut recent = panel()
        .key("home-recent")
        .size(left, rest)
        .padding(pad)
        .child(
            bar()
                .justify_between()
                .w_full()
                .child(if arr(&s.summary, "history").is_empty() {
                    section("快捷对战", "GAME MODE")
                } else {
                    section("最近对局", "MATCH HISTORY")
                })
                .child(
                    active(bar().h(30.).gap(4.).px(6.).key("history-all"))
                        .child(muted("全部战绩"))
                        .child(glyph("next", MUTED))
                        .on_press(|s: &mut State| s.jump(Page::Data)),
                ),
        )
        .child(el().h(head_gap))
        .child(rule());
    if arr(&s.summary, "history").is_empty() {
        recent = recent.child(crate::social::home_modes(
            s,
            left,
            rest - if dense { 14. } else { 24. },
        ));
    } else {
        let room = (rest - if dense { 62. } else { 84. }).max(50.);
        for (idx, g) in arr(&s.summary, "history")
            .iter()
            .take((room / 50.).floor().max(1.) as usize)
            .enumerate()
        {
            let result = num(g, "outcome");
            recent = recent.child(
                active(
                    bar()
                        .key(format!("recent-{idx}"))
                        .w_full()
                        .h(50.)
                        .gap(17.)
                        .px(6.),
                )
                .child(t(result_text(result), 15., 680., outcome_color(result)).w(48.))
                .child(muted(mode_name(txt(g, "mode"))).w(85.))
                .child(t(txt(g, "rival"), 15., 520., INK).grow(1.).min_w(0.))
                .child(muted(when(num(g, "ended_utc"))))
                .child(glyph("next", MUTED))
                .on_press(move |s: &mut State| s.modal = Modal::History(idx)),
            );
        }
    }
    let mut users = panel()
        .key("home-friends")
        .size(right, rest)
        .padding(if dense { 14. } else { 21. })
        .child(
            bar()
                .w_full()
                .justify_between()
                .child(side_heading("friends", "在线好友"))
                .child(t(
                    format!(
                        "{:02}",
                        arr(&s.desk, "roster")
                            .iter()
                            .filter(|p| flag(p, "online"))
                            .count()
                    ),
                    17.,
                    700.,
                    AMBER,
                )),
        )
        .child(el().h(if dense { 10. } else { 15. }))
        .child(rule())
        .child(el().h(if dense { 8. } else { 10. }));
    let friends_room = (rest - if dense { 112. } else { 134. }).max(53.);
    let others = arr(&s.desk, "roster")
        .iter()
        .filter(|p| flag(p, "online"))
        .take((friends_room / 53.).floor().max(1.) as usize)
        .collect::<Vec<_>>();
    if others.is_empty() {
        users = users.child(
            col()
                .w_full()
                .grow(1.)
                .center()
                .gap(8.)
                .child(t(
                    if s.online() {
                        "暂无在线好友"
                    } else if s.settings.kind == "offline" {
                        "离线游玩中"
                    } else {
                        "尚未连接大厅"
                    },
                    16.,
                    580.,
                    0xf1e5d6,
                ))
                .child(muted(if s.online() {
                    "等待好友使用同一测试服登录"
                } else if s.settings.kind == "offline" {
                    "不连大厅 · 本机收藏与存档照常可用"
                } else {
                    "登录后查看同服玩家 · 也可离线游玩"
                })),
        );
    } else {
        for p in others {
            let name = txt(p, "name");
            let id = txt(p, "id").to_owned();
            users = users.child(
                active(bar().h(51.).gap(10.).w_full().key(format!("friend-{id}")))
                    .child(sigil(name, 33.))
                    .child(t(name, 14., 570., INK).grow(1.).min_w(0.))
                    .child(dot(if flag(p, "busy") { GOLD } else { AMBER }))
                    .on_press(move |s: &mut State| {
                        s.jump(Page::Friends);
                        s.chosen = id.clone();
                    }),
            );
        }
        users = users.child(fill());
    }
    users = users.child(
        key("好友与约战", "friends", false, |s| {
            s.jump(Page::Friends)
        })
        .w_full()
        .h(36.),
    );
    col()
        .size(w, h)
        .px(margin)
        .py(py)
        .gap(gap)
        .child(
            row()
                .gap(18.)
                .child(hero(s, left, banner))
                .child(profile(s, right, banner)),
        )
        .child(playstyle(s, w - margin * 2.))
        .child(row().gap(18.).child(recent).child(users))
}
pub fn outcome_color(n: i64) -> u32 {
    match n {
        1 => AMBER,
        -1 => RED,
        _ => MUTED,
    }
}
fn tools(s: &State, w: f32, h: f32) -> El {
    let dense = h < 640.;
    let right = 332.;
    let left = w - 96. - right;
    let card_pad = if dense { 19. } else { 23. };
    let card_gap = if dense { 12. } else { 15. };
    let mut checks = col()
        .gap(if dense { 12. } else { 16. })
        .w(left)
        .child(section("启动与维护", "GAME CLIENT"));
    let mut card = panel()
        .key("tools-card")
        .padding(card_pad)
        .w_full()
        .gap(card_gap);
    if s.installed {
        card = card.child(side_heading("folder", "独立游戏副本"));
        if s.copy_root.is_empty() {
            // Older launchers do not report the final copy root yet.
            card = card.child(t("已找到当前 Windows 账户的独立副本", 16., 540., INK));
        } else {
            card = card.child(
                col()
                    .w_full()
                    .gap(6.)
                    .child(
                        bar()
                            .w_full()
                            .gap(8.)
                            .child(t("副本位置", 13., 650., GOLD))
                            .child(fill())
                            .child(t(
                                if s.copy_custom {
                                    "自定义位置"
                                } else {
                                    "默认位置"
                                },
                                12.,
                                560.,
                                if s.copy_custom { AMBER } else { MUTED },
                            )),
                    )
                    .child(path_box(s.copy_root.clone(), false, 42., "copy"))
                    .child(
                        bar().gap(9.)
                            .child(key("游戏目录", "open-client", false, |_| send("location\tclient\topen")).h(29.).px(12.))
                            .child(key("存档目录", "open-saves", false, |_| send("location\tsaves\topen")).h(29.).px(12.))
                            .child(key("备份目录", "open-backups", false, |_| send("location\tbackups\topen")).h(29.).px(12.)),
                    ),
            );
        }
        card = card
            .child(muted("进入前检查版本和组件，升级会先征求确认并备份。"))
            .child(
                bar()
                    .gap(12.)
                    .child(big_button(s, 174.))
                    .child(key("只检查环境", "check", false, |s| s.launch(true))),
            );
    } else {
        let copy = if s.copy_root.is_empty() {
            "将由默认位置准备（可点「更改位置…」自选）".to_string()
        } else {
            s.copy_root.clone()
        };
        let mut place = bar().gap(8.).child(
            key("更改位置…", "copy-location", false, |_| send("copy-location"))
                .h(36.)
                .px(15.),
        );
        if s.copy_custom {
            place = place.child(
                key(
                    "恢复默认位置",
                    "copy-reset",
                    false,
                    |_| send("copy-location-reset"),
                )
                .h(36.)
                .px(15.),
            );
        }
        card = card
            .child(side_heading("folder", "原版游戏目录"))
            .child(path_box(
                if s.source.is_empty() {
                    "尚未选择原版游戏目录（可选目录或 EXE）".to_string()
                } else {
                    s.source.clone()
                },
                s.source.is_empty(),
                39.,
                "source",
            ))
            .child(
                col()
                    .w_full()
                    .gap(6.)
                    .child(
                        bar()
                            .w_full()
                            .gap(8.)
                            .child(t("副本位置", 13., 650., GOLD))
                            .child(fill())
                            .child(t(
                                if s.copy_custom {
                                    "自定义位置"
                                } else {
                                    "默认位置"
                                },
                                12.,
                                560.,
                                if s.copy_custom { AMBER } else { MUTED },
                            )),
                    )
                    .child(path_box(copy, s.copy_root.is_empty(), 39., "copy"))
                    .child(place),
            )
            .child(muted(
                "首次准备约需 13 GB，建议副本盘预留 15 GiB；请选择本地 NTFS 磁盘上的纯英文路径。",
            ))
            .child(
                bar()
                    .gap(12.)
                    .child(big_button_as(s, 174., "准备并进入游戏"))
                    .child(key("选择目录", "folder", false, |_| send("folder")))
                    .child(key("选 EXE", "exe", false, |_| send("browse")))
                    .child(key("检查环境", "check", false, |s| s.launch(true))),
            );
    }
    checks = checks.child(card);
    let mut result = panel()
        .key("tools-result")
        .padding(if dense { 16. } else { 21. })
        .w_full()
        .gap(if dense { 10. } else { 13. })
        .child(side_heading("info", "本机诊断"));
    if !s.failure.is_empty() {
        result = result.child(paragraph(format!("{}  ·  {}", s.code, s.failure), 14., RED));
    } else if !s.phase.is_empty() {
        result = result
            .child(t(&s.phase, 15., 570., AMBER))
            .child(paragraph(&s.detail, 13., 0xe6d8c8));
    } else {
        result = result.child(muted("运行环境检查不会启动游戏或登录测试服。"));
    }
    result = result
        .child(rule())
        .child(t(&s.session_log, 12., 500., MUTED))
        .child(
            bar()
                .gap(10.)
                .child(key("导出排障包", "support", true, |_| send("support")))
                .child(key("复制诊断", "copy", false, |_| send("diagnostic")))
                .child(key("日志目录", "logs", false, |_| send("logs")))
                .child(key("本地配置与备份", "local-data", false, crate::backup::open)),
        );
    checks = checks.child(result);
    let mut side = panel()
        .key("tools-side")
        .w(right)
        .padding(21.)
        .gap(13.)
        .child(side_heading("info", "运行环境"));
    for (k, v) in [
        ("平台版本", s.settings.version.clone()),
        ("参考构建", "37.2.0  /  258741".into()),
        (
            "副本盘空间",
            if s.free < 0 {
                "待检查".into()
            } else {
                format!("{} GiB", s.free)
            },
        ),
        (
            "游戏进程",
            if s.local_game {
                "运行中"
            } else {
                "未运行"
            }
            .into(),
        ),
        (
            "战网",
            if s.battle_net {
                "运行中"
            } else {
                "未运行"
            }
            .into(),
        ),
        ("连接", s.settings.label.chars().take(25).collect()),
    ] {
        side = side.child(
            bar()
                .justify_between()
                .w_full()
                .child(muted(k))
                .child(t(v, 14., 590., INK)),
        );
    }
    side = side
        .child(rule())
        .child(muted("首次准备约需 15 GiB，可在准备窗口选择位置"))
        .child(t("程序不会自动上传日志或文件。", 13., 520., AMBER))
        .child(key("连接方式", "site", true, crate::settings::open))
        .child(key("版本与更新", "version-tools", false, |s| {
            s.modal = Modal::Release
        }))
        .child(key(
            if s.settings.automation {
                "本机 AI 接口 · 已开"
            } else {
                "本机 AI 接口 · 已关"
            },
            "toggle-automation",
            false,
            |s| {
                if s.settings.automation {
                    send("automation\t0");
                } else {
                    s.modal = Modal::Automation;
                }
            },
        ))
        .child(key("操作帮助", "guide", false, |s| {
            s.modal = Modal::Help
        }));
    row()
        .size(w, h)
        .px(36.)
        .py(if dense { 22. } else { 30. })
        .gap(24.)
        .child(checks)
        .child(side)
}
pub fn view(s: &State, cx: &mut Cx<State>) -> El {
    let (w, h) = (cx.window_width(), cx.window_height());
    let body_height = h - 58. - 39.;
    let body = match s.page {
        Page::Events => crate::events::page(s, w, body_height),
        Page::Puzzles => crate::puzzles::page(s, w, body_height),
        Page::Tools => tools(s, w, body_height),
        Page::Home => home(s, w, body_height),
        Page::Rank => crate::rank::leaderboard(s, w, body_height),
        Page::Data => crate::rank::stats(s, w, body_height),
        Page::Play => crate::social::play(s, w, body_height),
        Page::Library => crate::library::view(s, w, body_height),
        Page::Friends => crate::social::friends(s, w, body_height),
    };
    let mut footer = bar()
        .w_full()
        .h(39.)
        .px(25.)
        .fill(c(0x27160e))
        .gap(10.)
        .child(dot(if s.online() { AMBER } else { MUTED }))
        .child(t(s.running_label(), 13., 580., 0xe4d6c6))
        .child(
            active(bar().key("footer-server").h(31.).px(10.))
                .child(t(format!("◈  {}  ▾", s.settings.label), 13., 600., GOLD).max_w(260.))
                .on_press(crate::settings::open),
        )
        .child(fill());
    if !s.invite().is_empty() {
        let label = if flag(&s.desk, "incoming") {
            "收到约战邀请  →"
        } else if flag(&s.desk, "assigned") {
            if flag(&s.desk, "self_ready") {
                "已确认 · 等待对方  →"
            } else {
                "匹配成功，请确认  →"
            }
        } else {
            "约战等待中 · 可更换套牌  →"
        };
        footer = footer.child(
            active(bar().key("invite-link").px(13.).h(31.))
                .child(t(label, 14., 650., GOLD))
                .on_press(|s: &mut State| s.jump(Page::Friends)),
        );
    }
    if s.settings.guest_ready {
        footer = footer.child(key("复制邀请", "copy-guest", true, |_| send("peer-copy")).h(31.));
    }
    footer = footer
        .child(
            active(bar().h(32.).px(11.).key("versions"))
                .child(t(
                    if s.settings.latest.is_empty() {
                        "检查更新".to_string()
                    } else {
                        format!("新版本  {}", s.settings.latest)
                    },
                    13.,
                    680.,
                    GOLD,
                ))
                .on_press(|s: &mut State| s.modal = Modal::Release),
        )
        .child(t(
            if s.live {
                "F1  快捷键   ·   F6  约战   ·   F10  棋盘"
            } else {
                "F1  快捷键   ·   Windows  x64"
            },
            12.,
            500.,
            0xc2aa92,
        ))
        .child(t(&s.settings.version, 11., 700., 0xcfb8a1));
    if s.events.isolated {
        footer = bar()
            .w_full()
            .h(39.)
            .px(25.)
            .fill(c(0x27160e))
            .gap(12.)
            .child(dot(AMBER))
            .child(muted(
                "本机禁选  ·  选择后需确认锁定  ·  Ctrl+F 搜索  ·  回车筛选",
            ))
            .child(fill())
            .child(muted("记录只保存在裁判指定的文件中"));
    }
    let mut root = col()
        .size(w, h)
        .fill(c(BG))
        .child(crate::art::wood(w, h).absolute(0., 0.))
        .child(navigation(s, w))
        .child(body.key(format!("page-{}", s.page.name())))
        .child(footer);
    if !s.last_info.is_empty() && s.modal == Modal::None {
        root = root.child(
            active(
                bar()
                    .absolute((w - 560.) / 2., h - 108.)
                    .size(560., 52.)
                    .px(18.)
                    .radius(6.)
                    .fill(c(0x633d24))
                    .gap(14.),
            )
            .child(glyph("info", AMBER))
            .child(t(&s.last_info, 14., 570., INK).grow(1.).min_w(0.))
            .child(glyph("close", MUTED))
            .on_press(|s: &mut State| s.last_info.clear()),
        );
    }
    if s.season_menu {
        root = root.child(crate::rank::season_popup(s, w, h))
    }
    if s.modal != Modal::None || s.busy {
        root = root.child(dialog(s, w, h));
    }
    // Mouse side buttons (XButton1 = Back, XButton2 = Forward) bubble here from anywhere on the
    // page; dialogs own input while open. Keyboard history/refresh/search keys live in shortcuts.rs.
    root.on_button(crate::shortcuts::button)
}
// Show the complete destination before sending a code. Explicit breaks also
// handle a single long DNS label which a word wrapper cannot split.
fn login_destination(s: &State) -> El {
    let label = &s.settings.label;
    if s.settings.kind != "gateway" || label.len() <= 36 {
        return muted(format!("游戏已就绪   ·   {label}"));
    }
    let mut site = col().key("login-site-full").w_full().gap(1.);
    let characters: Vec<_> = label.chars().collect();
    for chunk in characters.chunks(32) {
        site = site.child(muted(chunk.iter().collect::<String>()));
    }
    site
}

fn dialog(s: &State, w: f32, h: f32) -> El {
    let overlay = el()
        .key("dialog")
        .absolute(0., 0.)
        .size(w, h)
        .fill(c(0x170a04).alpha(0.78))
        .center()
        .hit();
    let backup = s.modal == Modal::Backup;
    let prepare = s.modal == Modal::Prepare;
    let (dw, dp, dg) = if backup {
        (660., 22., 10.)
    } else if prepare {
        (580., 24., 12.)
    } else if s.modal == Modal::Login && s.settings.label.len() > 36 {
        (496., 22., 12.)
    } else if s.modal == Modal::Connection {
        (652., 22., 11.)
    } else if matches!(s.modal, Modal::Release | Modal::Update) {
        (592., 24., 13.)
    } else if s.modal == Modal::Help {
        (664., 22., 12.)
    } else {
        (496., 28., 18.)
    };
    let mut body = col()
        .key("dialog-body")
        .w(dw)
        .padding(dp)
        .gap(dg)
        .fill(c(0x382014))
        .border(1., c(0xb58447))
        .radius(7.)
        .shadow(12., 40., c(0).alpha(0.5));
    let title = match s.modal {
        Modal::PuzzleEdit => "编辑谜题副本",
        Modal::Automation => "开启本机 AI 接口",
        Modal::Backup => "本地配置与备份",
        Modal::Prepare => "准备独立游戏副本",
        Modal::Release => "版本与更新",
        Modal::Connection => "连接方式",
        Modal::Update if s.can_keep_components => "更新游戏组件，或沿用旧版离线玩",
        Modal::Update => "进入游戏前需要更新组件",
        Modal::Login => match s.settings.kind.as_str() {
            "host" => "开启好友主机",
            "join" => "加入好友主机",
            _ => "登录对战平台",
        },
        Modal::Help => "操作帮助与快捷键",
        Modal::None => "准备游戏",
        Modal::Profile(_) => "玩家数据",
        Modal::History(_) => "对局详情",
        Modal::RenameDeck(_) => "重命名套牌",
        Modal::ArchiveDeck(_) | Modal::DeleteDecks(_) => "删除套牌",
        Modal::ReadProfiles => "从游戏导入",
        Modal::UseDeck(_) => "选用个人套牌",
        _ => "确认约战",
    };
    let mut heading = bar()
        .w_full()
        .gap(10.)
        .child(logo())
        .child(t(title, 21., 700., INK))
        .child(fill());
    if s.modal != Modal::Update && !s.busy {
        heading = heading.child(
            active(el().size(30., 30.).center().key("dismiss").label("关闭对话框"))
                .child(glyph("close", MUTED))
                .on_press(|s: &mut State| {
                    if s.modal == Modal::Backup {
                        s.backup.close();
                    }
                    s.modal = Modal::None;
                    s.ticket.clear_and_hide();
                    s.remember_access = false;
                }),
        );
    }
    body = body.child(heading).child(rule());
    match &s.modal {
        Modal::PuzzleEdit => body=crate::puzzles::edit(body,s),
        Modal::Automation => body=body.child(paragraph("开启后，同一 Windows 账号下的程序可读取你当前可见的手牌与场面、切换平台页面、发起环境检查。仅对你信任的本机程序开放。",15.,INK))
            .child(paragraph("游戏启动和离线补卡需要本人确认。接口不能代打、登录、邀请、认输或读取对手手牌。可随时在工具页关闭。",14.,MUTED))
            .child(bar().gap(14.).child(fill()).child(key("取消","ai-cancel",false,|s|s.modal=Modal::None))
                .child(key("开启接口","ai-allow",true,|s|{send("automation\t1");s.modal=Modal::None;}))),
        Modal::Backup => body=crate::backup::modal(body,s),
        Modal::Prepare => body = prepare_modal(body, s),
        Modal::Release => body=crate::settings::release(body,s),
        Modal::Connection => body=crate::settings::connection(body,s),
        Modal::Login => {
            body = body
                .child(login_destination(s))
                .child(
                    col()
                        .gap(8.)
                        .w_full()
                        .child(t("玩家昵称", 14., 600., INK))
                        .child(
                            text_input(&s.who, TextStyle::new(16., 500.))
                                .key("login-name")
                                .label("玩家昵称")
                                .placeholder("让好友认出你", c(MUTED))
                                .single_line()
                                .on_edit(|s: &mut State| &mut s.who)
                                .h(46.)
                                .px(14.)
                                .py(11.)
                                .w_full()
                                .fill(c(0x23140e))
                                .color(c(INK))
                                .border(1., c(LINE))
                                .radius(4.),
                        ),
                )
                .child(if s.settings.kind=="host" {
                    col().gap(8.).child(bar().gap(8.)
                        .child(tab("双人主机","duel-host",!s.team_host,|s:&mut State|s.team_host=false))
                        .child(tab("赛事主机","team-host",s.team_host,|s:&mut State|s.team_host=true)))
                        .child(paragraph(if s.team_host {
                            "最多五名访客，共用本次邀请。主机保留完整回放，请仅邀请可信人员。"
                        }else{"确认后在所选地址开启加密主机。点「复制邀请」，仅将本次邀请私发给对手。"},14.,GOLD))
                }else{
                    col()
                        .gap(8.)
                        .w_full()
                        .child(t(if s.settings.kind=="join" {"主机邀请"} else {"玩家测试码"}, 14., 600., INK))
                        .child(
                            secret_input(&s.ticket, TextStyle::new(16., 500.))
                                .key("login-ticket")
                                .label(if s.settings.kind=="join" {"主机邀请"} else {"玩家测试码"})
                                .placeholder(if s.settings.kind=="join" {"粘贴 FH1. 开头的邀请"}else{"粘贴 24 位测试码"}, c(MUTED))
                                .single_line()
                                .on_secret_edit(|s: &mut State| &mut s.ticket)
                                .h(46.)
                                .px(14.)
                                .py(11.)
                                .w_full()
                                .fill(c(0x23140e))
                                .color(c(INK))
                                .border(1., c(LINE))
                                .radius(4.),
                        )
                })
                .child(if s.settings.kind == "gateway" {
                    let checked = s.remember_access;
                    let mut mark = el().size(21., 21.).center().radius(5.)
                        .border(1.5, c(if checked { AMBER } else { 0x8a6749 }))
                        .fill(c(if checked { 0x57381d } else { 0x2b180f }));
                    if checked {
                        mark = mark.child(glyph("check", AMBER));
                    }
                    let label = "在本机记住此服昵称和测试码";
                    active(bar().gap(9.).px(5.).h(34.).radius(5.))
                        .key("remember-login")
                        .label(label)
                        .role("checkbox")
                        .a11y_selected(checked)
                        .child(mark)
                        .child(t(label, 14., 600., if checked { GOLD } else { INK }))
                        .on_press(|s: &mut State| s.remember_access = !s.remember_access)
                } else { el() })
                .child(t(
                    if s.hint.is_empty() {
                        match s.settings.kind.as_str() { "host"=>"对局中游戏中断时，请保留平台，240 秒内可重连。","join"=>"仅接受认识的好友发来的邀请。","gateway" if s.remember_access => "加密保存，下次进入此服自动连接。共用电脑请勿勾选。",
                            _ => "仅用于本次连接，无需战网账号。" }
                    } else {
                        &s.hint
                    },
                    13.,
                    500.,
                    if s.hint.is_empty() { MUTED } else { RED },
                ))
                .child(
                    key(match s.settings.kind.as_str() {"host"=>"开启主机","join"=>"加入主机",_=>"连接对战服"}, "submit-login", true, State::login)
                        .w_full()
                        .h(46.),
                );
        }
        Modal::Update => {
            let mut actions = bar().gap(12.).child(key("取消启动", "update-cancel", false, |s| {
                send("confirm\tcancel");
                s.modal = Modal::None;
            }));
            if s.can_keep_components {
                actions = actions.child(key("沿用旧版离线玩", "update-no", false, |s| {
                    send("confirm\tno");
                    s.modal = Modal::None;
                }));
            }
            // Preserve every sentence of the launcher's one-line message. Highlight
            // version and component information separately from the backup and choice.
            let mut parts = s.detail.split_inclusive('。');
            let versions = parts.next().unwrap_or("");
            let components = parts.next().unwrap_or("");
            let safety: String = parts.by_ref().take(2).collect();
            let decision: String = parts.collect();
            body = body.child(paragraph(versions, 14., AMBER));
            if !components.is_empty() {
                body = body.child(paragraph(components, 16., INK));
            }
            if !safety.is_empty() {
                body = body.child(paragraph(safety, 13., MUTED));
            }
            if !decision.is_empty() {
                body = body.child(rule()).child(paragraph(decision, 14., INK));
            }
            body = body.child(
                actions.child(key("备份并更新", "update-yes", true, |s| {
                    send("confirm\tyes");
                    s.modal = Modal::None;
                })),
            );
        }
        Modal::None => {
            body = body
                .child(
                    bar()
                        .w_full()
                        .justify_between()
                        .child(t(&s.phase, 17., 670., INK))
                        .child(t(format!("{} %", s.percent), 17., 750., AMBER)),
                )
                .child(
                    el().h(6.).w_full().fill(c(0x5f3c25)).radius(3.).child(
                        el().h(6.)
                            .w(4.37 * s.percent as f32)
                            .radius(3.)
                            .fill(c(AMBER)),
                    ),
                )
                .child(paragraph(&s.detail, 14., 0xefe0cf))
                .child(
                    bar()
                        .gap(12.)
                        .child(key("复制诊断", "progress-copy", false, |_| {
                            send("diagnostic")
                        }))
                        .child(key("日志目录", "progress-logs", false, |_| {
                            send("logs")
                        })),
                );
        }
        Modal::Help => {
            let mut steps = col().gap(7.).grow(1.).min_w(0.);
            for (a, b) in [
                (
                    "01   初次准备",
                    "选择原版目录与独立副本位置，确认后开始复制；原版只读。",
                ),
                (
                    "02   连接方式",
                    "首页「游玩方式」可切换对战服、离线或直连；离线不连服务器。",
                ),
                (
                    "03   选择对手",
                    "点游戏的好友按钮或按 F6。选牌后按 D 应用，受邀服默认房规可按 Q 匹配。",
                ),
                (
                    "04   双方确认",
                    "双方确认后等待进场。F10 打开棋盘，F11 重新同步并继续本局。",
                ),
                ("05   对局结束", "点击继续约战或按空格。游戏不退出。"),
                (
                    "06   中断续局",
                    "游戏关闭时会下线。直连对局请保留平台，240 秒内重新进入。",
                ),
            ] {
                steps = steps.child(
                    col()
                        .gap(3.)
                        .child(t(a, 14., 650., AMBER))
                        .child(paragraph(b, 12.5, 0xe6d8c8)),
                );
            }
            let mut keys = col().gap(7.).grow(1.).min_w(0.);
            for (label, detail) in crate::shortcuts::HELP {
                keys = keys.child(
                    col()
                        .gap(2.)
                        .child(t(label, 13.5, 680., GOLD))
                        .child(paragraph(detail, 12.5, 0xe6d8c8)),
                );
            }
            body = body
                .child(
                    row()
                        .gap(22.)
                        .w_full()
                        .items_start()
                        .child(steps)
                        .child(el().w(1.).h_full().fill(c(LINE)))
                        .child(keys),
                )
                .child(rule())
                .child(muted(
                    "游戏主页 F7 调整本档设置，F12 打开谜题。Esc 或 F1 关闭本页。",
                ));
        }
        Modal::History(_) | Modal::Profile(_) => body = crate::rank::detail(body, s),
        Modal::RenameDeck(_)
        | Modal::ArchiveDeck(_)
        | Modal::DeleteDecks(_)
        | Modal::ReadProfiles
        | Modal::UseDeck(_) => {
            body = crate::library::dialog(body, s)
        }
        _ => body = crate::social::answer(body, s),
    }
    overlay.child(body)
}
