# K3s and Kubernetes reference

## 默认模型

默认资源只包括：

- namespace
- 一个 `SoloStone.Platform` Deployment
- 一个 ClusterIP Service
- 一个 ReadWriteOnce PVC

没有 Ingress、LoadBalancer、NodePort、公共 DNS、公共 TLS 或在线账号服务。

## 镜像准备

```bash
docker build -f deploy/local-research/Dockerfile.platform -t freehearthstone/platform:local .
```

在 K3s 中可以把镜像导入节点运行时，也可以推送到部署者控制的私有 registry。不要把研究镜像推到公开 registry。

## 部署

```bash
kubectl apply -k deploy/local-research/k8s
kubectl -n freehearthstone-lab get pods,svc,pvc
kubectl -n freehearthstone-lab describe deployment freehearthstone-platform
```

Pod 使用 `status.podIP` 作为 `--bind`。平台只接受回环或私网地址。Service 只提供集群内部访问，临时访问使用 `kubectl port-forward`。

## 扩容

单 realm 不扩副本。扩容使用 realm 分片：

```text
freehearthstone-platform-a  replicas=1  data-a  ruleset-a
freehearthstone-platform-b  replicas=1  data-b  ruleset-b
```

上层分配器可以按 realm、规则版本或赛事分发连接。不要把同一 realm 的房间放在两个 Pod 中。

## 探针

TCP readiness 只代表端口接受连接。完成部署前还要执行：

1. `hello` 版本协商
2. `ping` / `pong`
3. 房间创建和加入
4. 两个独立座位的合法动作
5. `phase=finished` 结算
6. 回放和公开回执核对

## 回滚

```bash
kubectl -n freehearthstone-lab rollout history deployment/freehearthstone-platform
kubectl -n freehearthstone-lab rollout undo deployment/freehearthstone-platform
kubectl -n freehearthstone-lab rollout status deployment/freehearthstone-platform
```

规则版本、数据卷和回放必须一起回滚。不要让新规则写出的存档交给旧版本继续修改。
