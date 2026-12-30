# FreeHearthstone 本地服务端部署手册

本文描述服务端代码的本地学习、回环测试和隔离集群部署。项目不提供官方在线服务、真实域名、真实 IP、玩家码、公共 WSS 入口或运营账号。文中的 `example.org`、`127.0.0.1`、`172.30.0.0/24` 和 `10.42.0.0/16` 都是占位或本地网络示例。

服务端代码仍然完整保留。部署者可以用它研究房间、规则、匹配、BP、观战、回放、重连和权威结算。部署结果只属于部署者控制的环境。公开发行包必须使用空的 `FreeHearthstone.servers.json`。

## 1. 架构边界

```text
玩家协议客户端 ── TCP / JSON Lines ──> SoloStone.Server.Host
                                      │
                                      ├── SoloStone.Server.Core
                                      ├── SoloStone.Server.Rules
                                      └── SabberStoneCore

SoloStone.Platform ── 管理生命周期、realm、运营台和持久化目录
SoloStone.PlayerGateway ── 可选的受控入口，只在研究环境启用
SoloStone.MatchLab ── 桌面玩家窗口和本机游戏桥
```

`SoloStone.Server.Host` 是一局比赛的权威进程。一个 realm 只允许一个权威副本处理正在进行的房间。负载均衡器不能把同一局的连续消息轮流转给多个 Host 副本。

安全的扩展方式是按 realm 分片。每个 realm 拥有独立端口、数据目录、规则版本和单一 Host 副本。多个 realm 可以由上层目录服务或人工配置分配给不同玩家。

## 2. 本机回环启动

先在仓库根目录完成 SDK、NuGet 和测试依赖准备。

```powershell
dotnet run -c Release --project server/src/SoloStone.Platform -- \
  --data "$env:TEMP\FreeHearthstone-Lab" \
  --bind 127.0.0.1 \
  --port 17890 \
  --admin-port 17889
```

Linux 使用相同参数。

```bash
dotnet run -c Release --project server/src/SoloStone.Platform -- \
  --data "$HOME/.local/state/freehearthstone-lab" \
  --bind 127.0.0.1 \
  --port 17890 \
  --admin-port 17889
```

玩家协议示例可以连接 `127.0.0.1:17890`。管理页默认只绑定回环地址。停止进程即可释放本地 realm。不要把 `17890`、`17889` 或任何调试端口映射到公网。

## 3. Docker Compose 单机部署

仓库提供本地研究模板。

```bash
docker compose -f deploy/local-research/docker-compose.yml up --build
```

模板默认使用独立的 `172.30.0.0/24` Docker 网络。平台容器固定使用 `172.30.0.10`，玩家端口只映射到宿主机回环地址。

```text
宿主机 127.0.0.1:17890
    │
    ▼
Compose platform 容器 172.30.0.10:17890
```

默认 Compose 文件只启动 `SoloStone.Platform`。它不会启动 PlayerGateway，不会生成账号，不会读取玩家码，也不会携带站点预设。需要查看日志时使用下面的命令。

```bash
docker compose -f deploy/local-research/docker-compose.yml logs -f platform
docker compose -f deploy/local-research/docker-compose.yml ps
docker compose -f deploy/local-research/docker-compose.yml down
```

平台数据挂载到命名卷 `freehearthstone-platform-data`。销毁容器不会自动删除该卷。只有确认数据不再需要时，才由部署者明确执行卷清理。

## 4. K3s / Kubernetes 单 realm

Kubernetes 模板位于 `deploy/local-research/k8s/`。它默认创建一个 namespace、一个平台 Deployment、一个 ClusterIP Service 和一个本地 PVC。没有 Ingress、LoadBalancer、NodePort 或公网证书。

```bash
kubectl apply -k deploy/local-research/k8s
kubectl -n freehearthstone-lab get pods,svc,pvc
kubectl -n freehearthstone-lab port-forward svc/freehearthstone-platform 17890:17890
```

Pod 使用 Downward API 读取自己的 `status.podIP`，再把该私网地址传给 `--bind`。这样无需把某台机器的地址写入源码或配置。

平台 Deployment 默认 `replicas: 1`。这是一项有意的权威性约束。当前 Host 的房间状态和比赛日志由单一进程维护，直接把 replicas 改成 2 会导致同一 realm 出现两个裁判。

## 5. 多 realm 和负载均衡

需要增加容量时，使用 realm 分片。

```text
realm-a  ── platform-a Deployment replicas=1 ── platform-a Service
realm-b  ── platform-b Deployment replicas=1 ── platform-b Service
realm-c  ── platform-c Deployment replicas=1 ── platform-c Service
```

上层选择逻辑可以按规则版本、赛事、实验组或玩家分配 realm。每个 realm 单独保存：

- 规则版本和房规
- 对局日志与回放
- 重连窗口
- 赛事 BP 状态
- 牌序和公共回执
- 管理员策略

TCP 或 WebSocket 入口可以使用连接级负载均衡。对已经建立的连接必须保持会话粘性。不能在每条消息上做无状态轮询。

如果部署 PlayerGateway，至少满足以下条件。

1. Gateway 与同一个 realm 之间使用固定的 Service DNS 或私网地址。
2. Gateway 入口使用连接级粘性，不能把一个 WebSocket 连接迁移到另一副本。
3. 账号文件、测试码文件和棋盘公钥由只读 Secret 或权限受控卷提供。
4. Gateway 的 `Bind` 和 `AllowPrivateClients` 只在集群内部使用。公开 Ingress 需要另行进行法律、身份、TLS、限流和日志审查。
5. 公开发行包不携带 Gateway 配置。配置只在部署者自己的研究环境中创建。

当前建议 Gateway 先保持单副本。多副本需要额外的会话存储、连接粘性和故障切换测试。平台 Host 的扩容和 Gateway 的扩容是两个独立问题。

## 6. 配置和 Secret 边界

公开仓库只能保存无凭据的示例。实际部署配置放在仓库外，使用权限受控目录或 Kubernetes Secret。

```json
{
  "host": "gateway.example.org",
  "bind": "127.0.0.1",
  "port": 18443,
  "realm_address": "127.0.0.1",
  "realm_port": 17890,
  "allow_private_clients": false
}
```

`realm_address` 可以是回环地址、私网 IPv4 或只解析到私网 IPv4 的集群 Service DNS。程序会解析地址并拒绝没有私网结果的配置。不要把公网目标、真实公司域名、玩家码、TLS 私钥或账号文件写进 Git。

## 7. 健康检查和回滚

当前平台没有把业务健康检查伪装成对局成功。部署验收应分成几层。

1. 进程层面确认平台进程存在。
2. 监听层面确认 `17890` 只在预期网络可达。
3. 协议层面使用 `hello`、`ping` 和版本协商检查。
4. 规则层面运行 `server/tests/SoloStone.Server.Integration.Tests`。
5. 对局层面运行两名独立协议客户端和回放核对。

Kubernetes 的 TCP readiness 只能说明端口接受连接。它不能证明规则版本、房间状态或回放一致。

升级前保留上一版镜像、Deployment 清单、规则文件和数据卷快照。出现异常时按以下顺序回退。

```bash
kubectl -n freehearthstone-lab rollout history deployment/freehearthstone-platform
kubectl -n freehearthstone-lab rollout undo deployment/freehearthstone-platform
kubectl -n freehearthstone-lab rollout status deployment/freehearthstone-platform
```

不要把已经按新规则锁定的对局交给旧规则进程继续写入。对局版本和规则快照必须一致。

## 8. 公开发行限制

公开发行前检查下面几项。

- `FreeHearthstone.servers.json` 是 `[]`
- 没有真实域名、真实 IP、玩家码、账号库或反向代理配置
- 没有 PlayerGateway Release 成品
- 没有 `SoloStone-Platform-*` 运营包进入玩家 Release
- README 和 Skill 明确写明本地学习边界
- Docker/Kubernetes 清单使用占位符和回环或集群内 Service
- 发布流程不会执行在线服务激活

该手册支持本地和私有集群研究。它不授权运营公共对战服务，也不改变 Blizzard 或其他权利人的许可边界。
