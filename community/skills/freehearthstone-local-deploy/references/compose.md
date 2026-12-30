# Docker Compose reference

## 适用范围

Compose 模板用于单机本地研究。默认只发布 `127.0.0.1:17890`，不提供远程玩家入口。

## 启动

```bash
docker compose -f deploy/local-research/docker-compose.yml config
docker compose -f deploy/local-research/docker-compose.yml up --build
```

先运行 `config` 查看展开后的端口、卷和网络。配置中不应出现真实域名、真实 IP、账号、Token 或证书路径。

## 数据边界

- 平台数据放在独立命名卷
- 源码只读复制到镜像构建阶段
- 容器使用 `read_only: true`
- `/tmp` 使用受限 tmpfs
- 删除容器不会自动删除数据卷
- 不挂载 Docker Socket
- 不挂载玩家 HOME、游戏本体、账号目录或私有日志

## 连接验证

宿主机只通过 `127.0.0.1` 访问玩家端口。验证应使用协议客户端和本地测试，而不是浏览器猜测。

```bash
docker compose -f deploy/local-research/docker-compose.yml ps
docker compose -f deploy/local-research/docker-compose.yml logs --tail=100 platform
```

## 扩展

不要直接把 `platform` 扩成多个副本。多个 realm 应使用多个 Compose project 或多个 service 实例，并为每个实例分配独立数据卷和规则版本。
