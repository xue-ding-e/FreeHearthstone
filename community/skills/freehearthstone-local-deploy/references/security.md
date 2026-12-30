# Security and legal boundary reference

## 不要写入仓库

- 真实域名和 IP
- 玩家码、账号、密码和 Token
- TLS 私钥、管理密钥和设备私钥
- 真实玩家存档、完整回放和未脱敏日志
- 游戏客户端、客户端 DLL、原始资源和提取文件
- 真实反向代理、Ingress、DNS 或生产 Service 配置

## 公开发行门禁

公开玩家包必须满足：

```text
FreeHearthstone.servers.json == []
没有 PlayerGateway Release 成品
没有 SoloStone-Platform-* 运营包
没有真实入口或玩家码
```

## 集群边界

默认使用 ClusterIP、私有网络和连接级粘性。任何 Ingress、LoadBalancer、NodePort、公网证书或公共 DNS 都需要部署者自己进行单独审查。

## 日志

保留非敏感的版本、realm、规则 ID、阶段和错误码。不要记录 Authorization 头、Cookie、玩家码、完整牌序、私钥或对手隐藏状态。

## 运营结论

“本地学习”“非商业”“开源”和“没有官方关系”都是项目定位信息。它们不构成第三方游戏、素材、协议或商标的授权。Skill 只能帮助建立受控实验环境，不能给出法律许可。
