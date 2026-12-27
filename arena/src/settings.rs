//! User choices and view state. The launcher owns persistence and validation.
use crate::art::*;
use crate::model::{Modal, State, send};
use rune::{El, ScrollSpec, TextEdit, TextStyle, col, el, text_input};

#[derive(Clone, Default)]
pub struct PresetStatus {
    pub address: String,
    pub state: String,
    pub ms: i64,
}

pub struct Settings {
    pub kind: String,
    pub address: String,
    pub label: String,
    pub presets: Vec<String>,
    pub choice: String,
    pub entry: TextEdit,
    pub pin: TextEdit,
    pub error: String,
    pub automatic: bool,
    pub automation: bool,
    pub version: String,
    pub latest: String,
    pub message: String,
    pub progress: i32,
    pub checking: bool,
    pub guest_ready: bool,
    // Preset-site management: reachability results and bundled defaults come from the launcher.
    pub preset_status: Vec<PresetStatus>,
    pub preset_checking: bool,
    pub builtin: Vec<String>,
    pub preset_addr: TextEdit,
    pub preset_pin: TextEdit,
    pub preset_adding: bool,
    pub remembered_access: bool,
    pub confirm_forget: bool,
    // Update pipeline: the chosen install mode, whether a verified release is staged for it, and
    // the previous version kept for an explicit rollback.
    pub mode: String,
    pub staged: bool,
    pub previous: String,
}
impl Default for Settings {
    fn default() -> Self {
        Self {
            kind: "offline".into(),
            address: String::new(),
            label: "离线".into(),
            presets: vec![],
            choice: "offline".into(),
            entry: TextEdit::new(""),
            pin: TextEdit::new(""),
            error: String::new(),
            automatic: true,
            automation: false,
            version: String::new(),
            latest: String::new(),
            message: String::new(),
            progress: -1,
            checking: false,
            guest_ready: false,
            preset_status: vec![],
            preset_checking: false,
            builtin: vec![],
            preset_addr: TextEdit::new(""),
            preset_pin: TextEdit::new(""),
            preset_adding: false,
            remembered_access: false,
            confirm_forget: false,
            mode: "portable".into(),
            staged: false,
            previous: String::new(),
        }
    }
}
pub fn open(s: &mut State) {
    let kind = s.settings.kind.clone();
    open_as(s, &kind);
}
/// Open the connection dialog on a specific mode. Choosing a mode that is not the saved one
/// starts from an empty (or preset) address; the player still confirms before anything is saved.
pub fn open_mode(s: &mut State, mode: &str) {
    open_as(s, mode);
}
fn open_as(s: &mut State, mode: &str) {
    let opts = &mut s.settings;
    opts.choice = mode.into();
    opts.confirm_forget = false;
    opts.preset_adding = false;
    let value = if mode == opts.kind {
        opts.address.as_str()
    } else if mode == "gateway" {
        opts.presets.first().map(String::as_str).unwrap_or("")
    } else {
        ""
    };
    opts.entry = TextEdit::new(value);
    opts.pin = TextEdit::new("");
    opts.error.clear();
    s.modal = Modal::Connection;
}
/// Home "play style" shortcuts. Everything is confirmed by the launcher: this only sends the
/// same protocol messages the connection dialog uses, and the rendered highlight follows the
/// `connection` / `connection-saved` / `connection-error` events.
pub fn pick_mode(s: &mut State, mode: &str) {
    if s.busy {
        s.notice("正在准备游戏，完成或取消后可切换游玩方式。");
        return;
    }
    if s.live {
        s.notice("游戏运行中，请先正常退出游戏再切换游玩方式。");
        return;
    }
    let kind = s.settings.kind.clone();
    match mode {
        "offline" => {
            if kind == "offline" {
                s.notice("当前已是离线游玩，不连接服务器，使用本机收藏与存档。");
            } else {
                send("connection\toffline\t\t");
            }
        }
        "gateway" => {
            if kind == "gateway" {
                open(s);
            } else if let Some(preset) = s
                .settings
                .presets
                .iter()
                .map(|p| p.trim())
                .find(|p| !p.is_empty() && !p.chars().any(char::is_control))
            {
                send(&format!("connection\tgateway\t{preset}\t"));
            } else {
                open_mode(s, "gateway");
            }
        }
        "host" | "join" => open_mode(s, mode),
        _ => {}
    }
}
pub fn event(s: &mut State, p: &[&str]) {
    let f = |i: usize| p.get(i).copied().unwrap_or("");
    let opts = &mut s.settings;
    match f(0) {
        "peer-ready" => {
            opts.guest_ready = f(1) == "1";
            if opts.guest_ready {
                s.notice("已开启主机。请点击「复制邀请」并私发给对手。");
            }
        }
        "connection" => {
            if opts.kind != f(1) || opts.address != f(2) {
                s.who = TextEdit::new("");
                s.ticket.clear_and_hide();
                s.remember_access = false;
            }
            opts.confirm_forget = false;
            opts.kind = f(1).into();
            opts.address = f(2).into();
            opts.label = f(3).into();
            opts.automation = f(4) == "1";
            opts.presets = f(5)
                .split(',')
                .filter(|v| !v.is_empty())
                .map(String::from)
                .collect();
            opts.error = f(6).into();
            opts.preset_status = f(7)
                .split(';')
                .filter_map(|row| {
                    let mut it = row.split('|');
                    let address = it.next()?.trim().to_string();
                    let state = it.next()?.to_string();
                    let ms = it.next().and_then(|v| v.parse().ok()).unwrap_or(-1);
                    if address.is_empty() || state.is_empty() {
                        return None;
                    }
                    Some(PresetStatus { address, state, ms })
                })
                .collect();
            opts.preset_checking = f(8) == "1";
            opts.builtin = f(9)
                .split(',')
                .filter(|v| !v.is_empty())
                .map(String::from)
                .collect();
            // The launcher acknowledges a saved or removed site in the event that carries the new
            // list; only then is the add form closed, so a rejected entry keeps the player's input.
            if !f(10).is_empty() {
                opts.preset_adding = false;
                opts.preset_addr = TextEdit::new("");
                opts.preset_pin = TextEdit::new("");
                opts.error.clear();
            }
            opts.remembered_access = opts.kind == "gateway" && f(11) == "1";
            if !f(6).is_empty() {
                s.notice(f(6));
            }
        }
        "connection-error" => {
            opts.error = f(1).into();
            if !f(1).is_empty() {
                s.notice(f(1));
            }
        }
        "connection-saved" => {
            if s.modal == Modal::Connection {
                s.modal = Modal::None;
            }
            s.notice(format!("连接方式已保存  ·  {}", f(1)));
        }
        "release" => {
            opts.version = f(1).into();
            opts.latest = f(2).into();
            opts.message = f(3).into();
            opts.automatic = f(4) == "1";
            opts.progress = f(5).parse().unwrap_or(-1);
            opts.checking = f(7) == "1";
            if !f(8).is_empty() {
                opts.mode = if f(8) == "installed" { "installed".into() } else { "portable".into() };
            }
            opts.staged = f(9) == "1";
            opts.previous = f(10).into();
            // An automatic check announces a newer release only when the player is idle and no
            // other dialog is open. Acknowledge either way so the launcher can retry later instead
            // of dropping the offer; it never auto-downloads or restarts anything on its own.
            let offered = opts.latest.clone();
            if f(6) == "1" && !offered.is_empty() {
                if !s.busy && !s.live && matches!(s.modal, Modal::None | Modal::Release) {
                    s.modal = Modal::Release;
                    send(&format!("release-ack\t1\t{offered}"));
                } else {
                    send(&format!("release-ack\t0\t{offered}"));
                }
            }
        }
        _ => {}
    }
}
fn editor(s: &State, pin: bool) -> El {
    let input = if pin {
        &s.settings.pin
    } else {
        &s.settings.entry
    };
    let label = if pin { "棋盘公钥" } else { "连接地址" };
    text_input(input, TextStyle::new(15., 550.))
        .key(if pin { "site-pin" } else { "site-address" })
        .label(label)
        .placeholder(
            if pin {
                "棋盘公钥（预设站点可留空，切勿填写私钥）"
            } else if s.settings.choice == "gateway" {
                "域名或 HTTPS 地址"
            } else {
                "IPv4 地址:端口"
            },
            c(MUTED),
        )
        .single_line()
        .on_edit(move |s: &mut State| {
            if pin {
                &mut s.settings.pin
            } else {
                &mut s.settings.entry
            }
        })
        .w_full()
        .h(44.)
        .px(13.)
        .py(10.)
        .radius(6.)
        .fill(c(0x21140f))
        .color(c(INK))
        .border(1., c(LINE))
}
fn preset_input(s: &State, pin: bool) -> El {
    let input = if pin {
        &s.settings.preset_pin
    } else {
        &s.settings.preset_addr
    };
    text_input(input, TextStyle::new(14., 520.))
        .key(if pin { "preset-pin" } else { "preset-address" })
        .label(if pin { "新预设的棋盘公钥" } else { "新预设的对战地址" })
        .placeholder(
            if pin {
                "棋盘公钥：P-256 公钥 Base64，124 个字符；留空可沿用已有站点"
            } else {
                "对战域名或 HTTPS 地址，例如 play.example.org"
            },
            c(MUTED),
        )
        .single_line()
        .on_edit(move |s: &mut State| {
            if pin {
                &mut s.settings.preset_pin
            } else {
                &mut s.settings.preset_addr
            }
        })
        .w_full()
        .h(40.)
        .px(12.)
        .py(9.)
        .radius(6.)
        .fill(c(0x21140f))
        .color(c(INK))
        .border(1., c(LINE))
}
/// Player-facing reachability line for one checked site. Only the gateway's own answer on
/// /hs/play counts as reachable; a parked or moved domain must not look healthy.
fn probe_label(state: &str, ms: i64) -> (String, u32) {
    match state {
        "ok" => (format!("可连通 · 需要测试码 · {ms} ms"), AMBER),
        "ws" => (format!("可连通 · {ms} ms"), AMBER),
        "busy" => (format!("可连通但正忙 · {ms} ms"), GOLD),
        "missing" => (format!("未找到对战网关 · {ms} ms"), RED),
        "unconfirmed" => (format!("可访问，未确认是对战网关 · {ms} ms"), RED),
        "redirect" => (format!("地址被重定向 · {ms} ms"), RED),
        "denied" => (format!("服务器拒绝访问 · {ms} ms"), RED),
        "server" => (format!("服务器异常（5xx）· {ms} ms"), RED),
        "timeout" => ("连接超时（5 秒）".into(), RED),
        "dns" => ("无法解析域名".into(), RED),
        "refused" => ("连接被拒绝".into(), RED),
        "tls" => ("TLS 证书校验失败".into(), RED),
        "network" => ("网络不可达".into(), RED),
        _ => ("无法连接".into(), RED),
    }
}
fn presets_section(mut body: El, s: &State) -> El {
    let opts = &s.settings;
    let mut header = bar()
        .w_full()
        .gap(8.)
        .child(t(format!("预设站点（{}）", opts.presets.len()), 14., 680., GOLD))
        .child(fill());
    if !opts.preset_adding {
        if opts.preset_checking {
            header = header.child(muted("正在检查连通性…"));
        } else if !opts.presets.is_empty() {
            header = header.child(
                key("一键检查", "preset-check-all", false, |s| {
                    if s.settings.preset_checking {
                        return;
                    }
                    send("preset-check");
                })
                .h(34.),
            );
        }
        header = header.child(
            key("添加预设…", "preset-add-toggle", false, |s| {
                s.settings.preset_adding = true;
                s.settings.preset_addr = TextEdit::new("");
                s.settings.preset_pin = TextEdit::new("");
                s.settings.error.clear();
            })
            .h(34.),
        );
        if !opts.builtin.is_empty() || opts.presets.is_empty() {
            header = header.child(
                key("恢复内置", "preset-reset", false, |_| send("preset-reset")).h(34.),
            );
        }
    }
    body = body.child(header);
    if opts.preset_adding {
        body = body
            .child(preset_input(s, false))
            .child(preset_input(s, true))
            .child(
                bar()
                    .w_full()
                    .gap(8.)
                    .child(key("保存预设", "preset-add", true, |s| {
                        let opt = &mut s.settings;
                        let address = opt.preset_addr.text.trim().to_string();
                        let pin = opt.preset_pin.text.trim().to_string();
                        if address.is_empty()
                            || address.chars().chain(pin.chars()).any(char::is_control)
                            || address.len() > 286
                            || pin.len() > 124
                        {
                            opt.error = "请填写对战域名（或 HTTPS 地址）。新增站点还需要 124 位棋盘公钥。".into();
                            return;
                        }
                        send(&format!("preset-add\t{address}\t{pin}"));
                        opt.error.clear();
                    }))
                    .child(key("取消", "preset-add-cancel", false, |s| {
                        s.settings.preset_adding = false;
                        s.settings.preset_addr = TextEdit::new("");
                        s.settings.preset_pin = TextEdit::new("");
                        s.settings.error.clear();
                    })),
            )
            .child(paragraph(
                "地址为对战域名或 HTTPS 地址；填写已有站点可更新它的棋盘公钥，内置站点留空公钥即恢复默认。公共密钥可公开，切勿填写私钥。",
                13.,
                MUTED,
            ));
        return body;
    }
    if opts.presets.is_empty() {
        return body.child(paragraph(
            "还没有预设站点。点「添加预设…」填写地址与棋盘公钥；内置列表被删除后也可用「恢复内置」找回。",
            13.,
            MUTED,
        ));
    }
    let mut list = col()
        .w_full()
        .gap(6.)
        .key("preset-list")
        .h((opts.presets.len().min(3) * 62 - 6) as f32)
        .min_h(0.)
        .scroll(ScrollSpec::default());
    for (index, address) in opts.presets.iter().enumerate() {
        let is_builtin = opts.builtin.iter().any(|b| b == address);
        let is_current = opts.kind == "gateway" && opts.address == *address;
        let chosen = opts.entry.text.trim() == address;
        let (status_text, status_color) = if opts.preset_checking {
            ("检查中…".to_string(), MUTED)
        } else if let Some(found) = opts.preset_status.iter().find(|r| r.address == *address) {
            probe_label(&found.state, found.ms)
        } else {
            ("尚未检查".to_string(), MUTED)
        };
        let mut row = bar()
            .w_full()
            .gap(8.)
            .child(t(address.clone(), 14., 650., INK).min_w(0.))
            .child(muted(if is_builtin { "内置" } else { "自定义" }));
        if is_current {
            row = row.child(t("当前", 12., 700., AMBER));
        }
        if chosen {
            row = row.child(t("已选用", 12., 700., GOLD));
        }
        let use_address = address.clone();
        let check_address = address.clone();
        let remove_address = address.clone();
        let actions = bar()
            .gap(6.)
            .child(
                key("选用", &format!("preset-use-{index}"), false, move |s| {
                    s.settings.confirm_forget = false;
                    s.settings.entry = TextEdit::new(&use_address);
                    s.settings.pin = TextEdit::new("");
                    s.settings.error.clear();
                })
                .h(32.),
            )
            .child(
                key("检查", &format!("preset-check-{index}"), false, move |s| {
                    if s.settings.preset_checking {
                        return;
                    }
                    send(&format!("preset-check\t{check_address}"));
                })
                .h(32.),
            )
            .child(
                key("删除", &format!("preset-remove-{index}"), false, move |_s| {
                    send(&format!("preset-remove\t{remove_address}"));
                })
                .h(32.),
            );
        let identity = col()
            .gap(3.)
            .min_w(0.)
            .grow(1.)
            .child(row)
            .child(t(status_text, 12., 600., status_color));
        list = list.child(
            bar()
                .w_full()
                .h(56.)
                .min_h(56.)
                .gap(12.)
                .px(10.)
                .radius(6.)
                .fill(c(if chosen { 0x59341d } else { 0x2b180f }))
                .child(identity)
                .child(actions),
        );
    }
    body.child(crate::scroll::attach(list))
}
pub fn connection(mut body: El, s: &State) -> El {
    let opts = &s.settings;
    let mut kinds = bar().gap(6.);
    for (mode, name) in [
        ("gateway", "对战服"),
        ("host", "做主机"),
        ("join", "加入主机"),
        ("offline", "离线"),
    ] {
        kinds = kinds.child(
            tab(
                name,
                &format!("kind-{mode}"),
                opts.choice == mode,
                move |s| {
                    let opt = &mut s.settings;
                    opt.choice = mode.into();
                    opt.confirm_forget = false;
                    opt.preset_adding = false;
                    opt.pin = TextEdit::new("");
                    opt.error.clear();
                    let value = if mode == opt.kind {
                        opt.address.as_str()
                    } else if mode == "gateway" {
                        opt.presets.first().map(String::as_str).unwrap_or("")
                    } else {
                        ""
                    };
                    opt.entry = TextEdit::new(value);
                },
            )
            .h(40.),
        );
    }
    body = body.child(kinds);
    if opts.choice == "offline" {
        body = body.child(paragraph(
            "启动本机游戏，不连接对战服；使用本机收藏与存档。需要完全断网时，请在版本窗口关闭自动检查。",
            14.,
            INK,
        ));
    } else {
        if opts.choice == "gateway" {
            body = body.child(paragraph(
                "连接对战服与同服好友约战；离线游玩不依赖服务器，可随时在首页切换。",
                14.,
                INK,
            ));
            body = presets_section(body, s);
            if opts.preset_adding {
                if !opts.error.is_empty() {
                    body = body.child(paragraph(&opts.error, 14., RED));
                }
                return body;
            }
        }
        body = body.child(editor(s, false));
        if opts.choice == "gateway" {
            let current = opts.remembered_access
                && opts.entry.text.trim() == opts.address
                && opts.pin.text.is_empty();
            let mut hint = bar().w_full().gap(8.);
            if current {
                hint = hint.child(muted(if opts.confirm_forget {
                    "下次进入此服需要重新填写昵称和测试码。"
                } else {
                    "已在本机记住此服昵称和测试码"
                })).child(fill());
                if opts.confirm_forget {
                    hint = hint
                        .child(key("保留记录", "forget-cancel", false, |s| {
                            s.settings.confirm_forget = false;
                        }).h(32.).px(11.))
                        .child(key("确认清除", "forget-confirm", true, |s| {
                            let site = &s.settings.address;
                            if s.settings.remembered_access && s.settings.entry.text.trim() == site
                                && s.settings.pin.text.is_empty() && !site.chars().any(char::is_control)
                            {
                                send(&format!("credential-forget\t{site}"));
                                s.settings.confirm_forget = false;
                            }
                        }).h(32.).px(11.));
                } else {
                    hint = hint.child(key("清除登录记录", "credential-forget", false, |s| {
                        s.settings.confirm_forget = true;
                    }).h(32.).px(13.));
                }
            } else {
                hint = hint.child(muted("自建服务器请向管理员索取棋盘公钥，切勿填写私钥。"));
            }
            body = if current {
                body.child(editor(s, true)).child(hint)
            } else {
                body.child(hint).child(editor(s, true))
            };
        } else {
            body = body.child(paragraph(
                if opts.choice == "host" {
                    "填写本机的 IPv4 地址，后接半角冒号和端口，例如 :17890。开启主机后才监听。"
                } else {
                    "填好友的可达 IP 和端口。跨网需要主机已有端口映射或使用虚拟局域网。"
                },
                14.,
                INK,
            ));
        }
    }
    if !opts.error.is_empty() {
        body = body.child(paragraph(&opts.error, 14., RED));
    }
    if s.live || s.busy {
        return body.child(paragraph("当前连接已锁定。退出游戏后即可更换。", 14., GOLD));
    }
    body.child(
        bar()
            .w_full()
            .gap(10.)
            .child(fill())
            .child(key("取消", "site-cancel", false, |s| {
                s.modal = Modal::None
            }))
            .child(key("保存选择", "site-save", true, |s| {
                let opt = &mut s.settings;
                let address = opt.entry.text.trim();
                let pin = opt.pin.text.trim();
                if address.chars().chain(pin.chars()).any(char::is_control)
                    || address.len() > 286
                    || pin.len() > 124
                {
                    opt.error = "地址或公钥的格式不正确。".into();
                    return;
                }
                send(&format!("connection\t{}\t{}\t{}", opt.choice, address, pin));
            })),
    )
}
pub fn release(mut body: El, s: &State) -> El {
    let opts = &s.settings;
    let status = if opts.message.is_empty() {
        "自动检查只查询发布站。选择下载站后，平台才会下载、校验并重启。"
    } else {
        &opts.message
    };
    body = body
        .child(
            bar()
                .w_full()
                .gap(9.)
                .child(t("FreeHearthstone", 18., 720., GOLD))
                .child(fill())
                .child(muted(format!("当前  {}", opts.version))),
        )
        .child(bar()
            .w_full()
            .gap(8.)
            .child(muted("更新方式"))
            .child(tab("免安装版", "mode-portable", opts.mode != "installed", |s| {
                if s.live || s.busy {
                    s.notice("游戏运行中，退出后再切换更新方式。");
                    return;
                }
                send("release-mode\tportable");
            }))
            .child(tab("安装版", "mode-installed", opts.mode == "installed", |s| {
                if s.live || s.busy {
                    s.notice("游戏运行中，退出后再切换更新方式。");
                    return;
                }
                send("release-mode\tinstalled");
            })));
    body = body.child(paragraph(
        if opts.mode == "installed" {
            "安装版：程序放入当前用户数据目录下的 Programs\\FreeHearthstone，并创建桌面与开始菜单快捷方式；更新会解压到同一安装目录并同步快捷方式。"
        } else {
            "免安装版：程序解压到当前用户目录下的独立版本文件夹，不写快捷方式；更新切换到新版本文件夹，旧版本保留用于回退。"
        },
        13.,
        MUTED,
    ));
    body = body.child(paragraph(status, 15., INK));
    if opts.progress >= 0 {
        body = body
            .child(
                col()
                    .gap(6.)
                    .child(
                        el().w(438.).h(7.).radius(4.).fill(c(0x211610)).child(
                            el().w(438. * opts.progress as f32 / 100.)
                                .h(7.)
                                .radius(4.)
                                .fill(c(GOLD)),
                        ),
                    )
                    .child(muted(format!(
                        "{}%  ·  正在下载并校验、解压更新，请保持窗口开启",
                        opts.progress
                    ))),
            )
            .child(key("取消下载", "update-stop", false, |_| {
                send("release-stop")
            }));
    } else if !opts.latest.is_empty() && !opts.checking {
        body = body.child(t(format!("新版本 {}", opts.latest), 16., 660., GOLD));
        if opts.staged {
            let row = bar().gap(12.).child(
                key("立即更新并重启", "update-apply", true, |s| {
                    if s.live || s.busy {
                        s.notice("游戏或准备操作仍在进行，请先正常退出游戏，再切换版本。");
                        return;
                    }
                    send("release-apply");
                })
                .w(222.)
                .h(46.),
            );
            body = body
                .child(row)
                .child(paragraph(
                    "新版本已按当前更新方式通过签名与摘要校验，并解压到独立版本目录。点「立即更新并重启」会关闭当前启动器并切到新版本；旧版本保留在本机，可用下方「回退」切回。",
                    14.,
                    MUTED,
                ));
        } else {
            body = body
                .child(
                    bar()
                        .gap(12.)
                        .child(key("国内下载并更新 · CNB", "get-cnb", true, |_| send("release-update\tcnb")).w(214.).h(46.))
                        .child(
                            key("海外下载并更新 · GitHub", "get-github", false, |_| send("release-update\tgithub"))
                                .w(217.)
                                .h(46.),
                        ),
                )
                .child(paragraph(
                    "选择下载站后，平台将校验签名、解压并自动重启。不会在游戏运行时替换或覆盖当前程序，游戏结束后可再点「立即更新并重启」。",
                    14.,
                    MUTED,
                ));
        }
    }
    // Rollback does not depend on a pending release: after updating to the newest version the
    // previous directory is still kept and can be started again from here.
    if !opts.previous.is_empty() && opts.progress < 0 && !opts.checking {
        body = body.child(
            bar()
                .w_full()
                .gap(10.)
                .child(
                    key(&format!("回退到 {}", opts.previous), "update-rollback", false, |s| {
                        if s.live || s.busy {
                            s.notice("游戏或准备操作仍在进行，请先正常退出游戏，再回退版本。");
                            return;
                        }
                        send("release-rollback");
                    })
                    .h(38.),
                )
                .child(muted("回退会保留存档和游戏副本。")),
        );
    }
    let mut actions = bar()
        .gap(10.)
        .child(key(
            if opts.automatic {
                "自动检查 · 已开"
            } else {
                "自动检查 · 已关"
            },
            "toggle-version",
            false,
            |s| {
                send(if s.settings.automatic {
                    "release-auto\t0"
                } else {
                    "release-auto\t1"
                });
            },
        ))
        .child(key("更新目录", "update-folder", false, |_| {
            send("release-folder")
        }));
    if !opts.checking && opts.progress < 0 {
        actions = actions.child(key("检查更新", "check-version", false, |_| {
            send("release-check")
        }));
    }
    body.child(rule()).child(actions)
}
