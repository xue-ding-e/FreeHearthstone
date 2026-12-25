//! User choices and view state. The launcher owns persistence and validation.
use crate::art::*;
use crate::model::{Modal, State, send};
use rune::{El, TextEdit, TextStyle, col, el, text_input};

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
        }
    }
}
pub fn open(s: &mut State) {
    let opts = &mut s.settings;
    opts.choice = opts.kind.clone();
    opts.entry = TextEdit::new(&opts.address);
    opts.pin = TextEdit::new("");
    s.modal = Modal::Connection;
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
            if !f(6).is_empty() {
                s.notice(f(6));
            }
        }
        "connection-error" => opts.error = f(1).into(),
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
            if f(6) == "1"
                && !opts.latest.is_empty()
                && !s.busy
                && !s.live
                && s.modal == Modal::None
            {
                s.modal = Modal::Release;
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
                "预设站点留空即可"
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
            "启动本机游戏，不连接对战服。需要完全断网时，请在版本窗口关闭自动检查。",
            15.,
            INK,
        ));
    } else {
        if opts.choice == "gateway" && !opts.presets.is_empty() {
            let i = opts
                .presets
                .iter()
                .position(|a| a == opts.entry.text.trim())
                .map_or(0, |i| (i + 1) % opts.presets.len());
            let preset = opts.presets[i].clone();
            body = body.child(
                bar().w_full().gap(9.).child(muted("预设站点")).child(
                    key(&preset.clone(), "next-preset", false, move |s| {
                        s.settings.entry = TextEdit::new(&preset);
                        s.settings.pin = TextEdit::new("");
                        s.settings.error.clear();
                    })
                    .max_w(330.),
                ),
            );
        }
        body = body.child(editor(s, false));
        if opts.choice == "gateway" {
            body = body
                .child(muted("自建服务器请向管理员索取棋盘公钥，切勿填写私钥。"))
                .child(editor(s, true));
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
        "自动检查只查询发布版本，不上传玩家信息。"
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
        .child(paragraph(status, 15., INK));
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
                        "{}%  ·  关闭窗口后仍会继续下载",
                        opts.progress
                    ))),
            )
            .child(key("取消下载", "update-stop", false, |_| {
                send("release-stop")
            }));
    } else if !opts.latest.is_empty() && !opts.checking {
        body=body.child(t(format!("下载 {}   ·   Windows x64",opts.latest),16.,660.,GOLD))
            .child(bar().gap(12.).child(key("CNB 国内","get-cnb",true,|_|send("release-get\tcnb")).w(207.).h(46.))
                .child(key("GitHub 海外","get-github",false,|_|send("release-get\tgithub")).w(217.).h(46.)))
            .child(paragraph("两个站点提供相同安装包，国内用户建议先选 CNB。下载会核对签名与文件摘要，不会自动替换正在使用的程序。",14.,MUTED));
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
        .child(key("下载目录", "update-folder", false, |_| {
            send("release-folder")
        }));
    if !opts.checking && opts.progress < 0 {
        actions = actions.child(key("检查更新", "check-version", false, |_| {
            send("release-check")
        }));
    }
    body.child(rule()).child(actions)
}
