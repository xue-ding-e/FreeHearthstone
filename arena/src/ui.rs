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
    for page in Page::ALL {
        let selected = page == s.page;
        let w = if small { 57. } else { 73. };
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
    for id in ["help", "min", "max", "close"] {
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
    let label = if s.busy {
        "正在准备"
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
    } else if !s.installed && s.source.is_empty() {
        "首次使用，请先选择本机原版炉石目录。".into()
    } else {
        if s.settings.kind == "offline" {
            "不连接对战服，使用本机收藏与存档。".into()
        } else {
            "选择模式和套牌，邀请好友同场对战。".into()
        }
    };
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
                .absolute(margin, 27.)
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
        .child(t(title, if compact { 36. } else { 44. }, 760., INK).absolute(margin, 58.))
        .child(
            t(detail, if compact { 14. } else { 15. }, 450., 0xffe2b2)
                .absolute(margin, if compact { 117. } else { 126. }),
        );
    let mut buttons = bar()
        .absolute(margin, h - 78.)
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
                    .child(muted("系统盘空间"))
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
fn home(s: &State, w: f32, h: f32) -> El {
    let margin = if w < 1200. { 28. } else { 42. };
    let right = (w * 0.249).clamp(278., 363.);
    let left = w - margin * 2. - right - 18.;
    let banner = (h * 0.402).clamp(250., 354.);
    let rest = h - 24. - banner - 18. - 24.;
    let mut recent = panel()
        .size(left, rest)
        .padding(22.)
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
        .child(el().h(14.))
        .child(rule());
    if arr(&s.summary, "history").is_empty() {
        recent = recent.child(crate::social::home_modes(s, left, rest));
    } else {
        for (idx, g) in arr(&s.summary, "history")
            .iter()
            .take(((rest - 94.) / 50.).floor().max(1.) as usize)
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
        .size(right, rest)
        .padding(21.)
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
        .child(el().h(15.))
        .child(rule())
        .child(el().h(10.));
    let others = arr(&s.desk, "roster")
        .iter()
        .filter(|p| flag(p, "online"))
        .take(((rest - 134.) / 53.).max(1.) as usize)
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
                    } else {
                        "尚未连接大厅"
                    },
                    16.,
                    580.,
                    0xf1e5d6,
                ))
                .child(muted(if s.online() {
                    "等待好友使用同一测试服登录"
                } else {
                    "登录后即可查看同服玩家"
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
        .py(24.)
        .gap(18.)
        .child(
            row()
                .gap(18.)
                .child(hero(s, left, banner))
                .child(profile(s, right, banner)),
        )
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
    let right = 332.;
    let left = w - 96. - right;
    let mut checks = col()
        .gap(16.)
        .w(left)
        .child(section("启动与维护", "GAME CLIENT"))
        .child(
            panel()
                .padding(23.)
                .w_full()
                .gap(15.)
                .child(side_heading(
                    "folder",
                    if s.installed {
                        "独立游戏副本"
                    } else {
                        "本机炉石目录"
                    },
                ))
                .child(t(
                    if s.installed {
                        "已找到当前 Windows 账户的独立副本"
                    } else if s.source.is_empty() {
                        "尚未选择原版游戏目录"
                    } else {
                        &s.source
                    },
                    16.,
                    540.,
                    INK,
                ))
                .child(muted(if s.installed {
                    "进入前检查版本和组件，升级会先征求确认并备份。"
                } else {
                    "可以选择游戏目录、Hearthstone.exe 或 Hearthstone Beta Launcher.exe。"
                }))
                .child(if s.installed {
                    bar().gap(12.).child(big_button(s, 174.)).child(key(
                        "只检查环境",
                        "check",
                        false,
                        |s| s.launch(true),
                    ))
                } else {
                    bar()
                        .gap(12.)
                        .child(key("选择目录", "folder", true, |_| send("folder")))
                        .child(key("选择 EXE", "exe", false, |_| send("browse")))
                        .child(key("检查环境", "check", false, |s| s.launch(true)))
                }),
        );
    let mut result = panel()
        .padding(21.)
        .w_full()
        .gap(13.)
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
        .w(right)
        .padding(21.)
        .gap(13.)
        .child(side_heading("info", "运行环境"));
    for (k, v) in [
        ("平台版本", s.settings.version.clone()),
        ("参考构建", "37.2.0  /  258741".into()),
        (
            "系统盘空间",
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
        .child(muted("首次准备建议系统盘预留 15 GiB"))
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
        .py(30.)
        .gap(24.)
        .child(checks)
        .child(side)
}
pub fn view(s: &State, cx: &mut Cx<State>) -> El {
    let (w, h) = (cx.window_width(), cx.window_height());
    let body_height = h - 58. - 39.;
    let body = match s.page {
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
        footer = footer.child(
            active(bar().key("invite-link").px(13.).h(31.))
                .child(t("有约战待处理  →", 14., 650., GOLD))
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
                "F6  好友约战      /      F10  进入棋盘"
            } else {
                "Windows  x64"
            },
            12.,
            500.,
            0xc2aa92,
        ))
        .child(t(&s.settings.version, 11., 700., 0xcfb8a1));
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
    root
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
    let mut body = col()
        .w(if backup { 660. } else { 496. })
        .padding(if backup { 22. } else { 28. })
        .gap(if backup { 10. } else { 18. })
        .fill(c(0x382014))
        .border(1., c(0xb58447))
        .radius(7.)
        .shadow(12., 40., c(0).alpha(0.5));
    let title = match s.modal {
        Modal::PuzzleEdit => "编辑谜题副本",
        Modal::Automation => "开启本机 AI 接口",
        Modal::Backup => "本地配置与备份",
        Modal::Release => "版本与更新",
        Modal::Connection => "连接方式",
        Modal::Update => "更新游戏组件",
        Modal::Login => match s.settings.kind.as_str() {
            "host" => "开启好友主机",
            "join" => "加入好友主机",
            _ => "登录对战平台",
        },
        Modal::Help => "操作帮助",
        Modal::None => "准备游戏",
        Modal::Profile(_) => "玩家数据",
        Modal::History(_) => "对局详情",
        Modal::RenameDeck(_) => "重命名套牌",
        Modal::ArchiveDeck(_) => "归档套牌",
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
            active(el().size(30., 30.).center().key("dismiss"))
                .child(glyph("close", MUTED))
                .on_press(|s: &mut State| {
                    if s.modal == Modal::Backup {
                        s.backup.close();
                    }
                    s.modal = Modal::None;
                    s.ticket.clear_and_hide();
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
        Modal::Release => body=crate::settings::release(body,s),
        Modal::Connection => body=crate::settings::connection(body,s),
        Modal::Login => {
            body = body
                .child(muted(format!("游戏已通过启动检查   ·   {}",s.settings.label)))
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
                    paragraph("确认后在所选地址开启加密主机。点「复制邀请」，仅将本次邀请私发给对手。",15.,GOLD)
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
                .child(t(
                    if s.hint.is_empty() {
                        match s.settings.kind.as_str() { "host"=>"退出游戏后主机会关闭，旧邀请失效。","join"=>"仅接受认识的好友发来的邀请。",_=>"无需战网账号。测试码仅在本次连接中使用。" }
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
            body = body.child(paragraph(&s.detail, 14., INK)).child(
                bar()
                    .gap(14.)
                    .child(key("暂不更新", "update-no", false, |s| {
                        send("confirm\tno");
                        s.modal = Modal::None;
                    }))
                    .child(key("备份并更新", "update-yes", true, |s| {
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
            for (a, b) in [
                (
                    "01   初次准备",
                    "工具页选择本机原版游戏，正常退出战网后启动。",
                ),
                (
                    "02   连接方式",
                    "左下角可选对战服、开主机、加入主机或离线。",
                ),
                (
                    "03   选择对手",
                    "直连需私发本次邀请。游戏主页按 F6 选择好友与套牌。",
                ),
                (
                    "04   双方确认",
                    "接受约战后，双方各按一次 F10 打开棋盘。",
                ),
                ("05   对局结束", "点击继续约战或按空格。游戏不退出。"),
                (
                    "06   保持连接",
                    "关闭平台时游戏继续运行。退出游戏会自动下线。",
                ),
            ] {
                body = body.child(
                    col()
                        .gap(5.)
                        .child(t(a, 15., 650., AMBER))
                        .child(t(b, 13., 450., 0xe6d8c8)),
                );
            }
        }
        Modal::History(_) | Modal::Profile(_) => body = crate::rank::detail(body, s),
        Modal::RenameDeck(_) | Modal::ArchiveDeck(_) | Modal::ReadProfiles | Modal::UseDeck(_) => {
            body = crate::library::dialog(body, s)
        }
        _ => body = crate::social::answer(body, s),
    }
    overlay.child(body)
}
