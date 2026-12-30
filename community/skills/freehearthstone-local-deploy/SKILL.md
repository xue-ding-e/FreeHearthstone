---
name: freehearthstone-local-deploy
description: 部署或复现 FreeHearthstone/SoloStone 的本地服务端、Docker Compose、K3s 或 Kubernetes 研究环境。只要用户提到部署服务端、docker-compose、Docker、K3s、Kubernetes、负载均衡、realm、网关、匹配服务、BP 服务或集群扩容，就使用本 Skill。它生成本地或私有集群配置，保留全部服务端代码，但禁止把真实域名、真实 IP、玩家码、生产 Secret、公共 WSS 或在线运营配置写入仓库、镜像或公开附件。
---

# FreeHearthstone local deployment

这个 Skill 只支持部署者自己控制的本机、回环网络、隔离 Docker 网络和私有 Kubernetes/K3s 集群。它帮助研究服务端架构和复现实验，不代表项目提供在线游戏服务，也不替部署者取得任何第三方游戏权利。

## 先确认边界

开始前核对以下条件。

1. 使用精确源码提交和对应规则版本。
2. 目标是本机或私有实验环境。
3. 不读取或请求玩家码、战网凭证、TLS 私钥、生产 Secret 或私人回放。
4. 不把真实域名、真实 IP、公共下载页、WSS 入口或生产配置写进 Git。
5. 公开玩家包必须含空的 `FreeHearthstone.servers.json`。

如果用户要求把服务发布到公共互联网，先说明这超出本 Skill 的默认范围。可以继续生成通用的私有集群材料，但不要提供真实运营配置、真实入口或生产切换操作。

## 读取参考文档

先读仓库中的 `docs/LOCAL-DEPLOYMENT.md`。根据请求再读：

- Docker 请求读取 `deploy/local-research/docker-compose.yml`、`Dockerfile.platform` 和 `references/compose.md`
- K3s/Kubernetes 请求读取 `deploy/local-research/k8s/` 和 `references/kubernetes.md`
- 凭据、TLS、Secret、Ingress 或负载均衡请求读取 `references/security.md`
- 匹配、BP、观战、回放和 realm 分片请求读取 `server/README.md`、`docs/PLAYER-PROTOCOL.md` 和 `docs/LOCAL-DEPLOYMENT.md`

## 架构原则

`SoloStone.Server.Host` 是一局对局的权威裁决者。一个 realm 只能有一个权威 Host 副本。不要把同一个 realm 的 Deployment 直接扩展到多个副本，也不要让普通四层负载均衡器按消息轮询同一条连接。

需要扩容时按 realm 分片。每个 realm 使用独立的规则版本、数据目录、端口、回放目录和单副本 Host。Gateway 的扩容与 Host 的扩容分开处理。Gateway 多副本需要连接粘性、共享账号文件和独立的恢复测试，默认保持单副本。

## 默认输出

每次部署任务都输出以下内容。

```text
1. 目标环境和源码提交
2. 组件图和数据目录
3. 配置文件与占位符说明
4. 启动命令
5. 健康检查命令
6. 回滚命令
7. 不会被自动完成的人工步骤
8. 风险和未验证边界
```

## 本机回环

优先使用：

```bash
dotnet run -c Release --project server/src/SoloStone.Platform -- \
  --data "$HOME/.local/state/freehearthstone-lab" \
  --bind 127.0.0.1 --port 17890 --admin-port 17889
```

检查进程、回环监听、协议 `hello` 和最小规则测试。不要把回环命令改成公网监听命令。

## Docker Compose

优先复用仓库模板。

```bash
docker compose -f deploy/local-research/docker-compose.yml up --build
```

核对容器名称、网络 CIDR、宿主机端口和命名卷。模板只发布 `127.0.0.1:17890`，不启动公共 Gateway，不生成玩家码，不挂载宿主机 Docker Socket，不挂载用户 HOME。

## K3s / Kubernetes

优先使用 Kustomize 模板。

```bash
docker build -f deploy/local-research/Dockerfile.platform -t freehearthstone/platform:local .
kubectl apply -k deploy/local-research/k8s
kubectl -n freehearthstone-lab get pods,svc,pvc
kubectl -n freehearthstone-lab port-forward svc/freehearthstone-platform 17890:17890
```

默认使用 ClusterIP 和一副本 Deployment。Pod 通过 Downward API 读取自己的私网地址。不要默认创建 Ingress、LoadBalancer、NodePort 或公网证书。

## 负载均衡检查

看到“加副本”“水平扩容”或“集群负载均衡”时，先区分：

- 单 realm 权威服务。保持一副本
- 多 realm 分片。每个 realm 一副本
- Gateway 入口。连接级粘性，不能按消息轮询
- 管理页。只在私网或回环暴露
- 公开入口。需要额外法律、身份、TLS、限流和审计评估

不要把“Pod Ready”写成“对局可用”。至少执行协议协商、房间创建、两名测试客户端、结算和回放核对。

## Secret 和配置

使用占位符，例如 `gateway.example.org`、`127.0.0.1` 和 `platform.freehearthstone-lab.svc.cluster.local`。真实值只存在部署者控制的未跟踪文件或 Secret 管理器中。

不要在聊天、日志、Issue、Skill、Dockerfile、Kustomize、Release 或示例命令中输出 Secret。读取配置时只报告路径、字段存在性、摘要和非敏感状态。

## 停止、回滚和清理

停止本地 Compose：

```bash
docker compose -f deploy/local-research/docker-compose.yml down
```

回滚 Kubernetes：

```bash
kubectl -n freehearthstone-lab rollout undo deployment/freehearthstone-platform
kubectl -n freehearthstone-lab rollout status deployment/freehearthstone-platform
```

不要自动删除 PVC、回放、规则快照或归档。只有目标明确属于本次研究任务，且没有活跃进程使用时，才清理临时目录。

## 最终报告

明确区分：

- 代码是否保留
- 本地或私有集群是否启动
- 是否提供任何真实入口
- 是否执行了真实玩家操作
- 是否完成了协议和双端对局验证
- 哪些只是模板
- 哪些需要部署者自己补入

永远不要把模板、单元测试、端口监听或单个 Pod 健康状态描述成真实多人游戏服务已经上线。
