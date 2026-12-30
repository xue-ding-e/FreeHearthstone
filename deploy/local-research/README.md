# Local research deployment assets

This directory is for a researcher-controlled loopback, Docker, or private-cluster environment. It does not contain a public gateway, a real domain, a player code, a certificate, or a production address.

## Docker Compose

```bash
docker compose -f deploy/local-research/docker-compose.yml up --build
```

Docker allocates the isolated bridge address. The primary realm rebinds to the container address on restart. The player port is published only on `127.0.0.1:17890`.

## Kubernetes and K3s

Build the image in the cluster's local registry or import it into the node runtime.

```bash
docker build -f deploy/local-research/Dockerfile.platform -t freehearthstone/platform:local .
kubectl apply -k deploy/local-research/k8s
kubectl -n freehearthstone-lab port-forward svc/freehearthstone-platform 17890:17890
```

The platform Deployment intentionally has one replica. Scale by creating one Deployment and Service per realm. Do not put two authority replicas behind one Service for the same realm.
