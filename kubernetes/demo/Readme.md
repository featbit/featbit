# Demo Kubernetes Ingress

Before migrating `ingress/ingress-demo-dino-game-vue.yaml` from the legacy Traefik class annotation to `spec.ingressClassName`, follow the [IngressClass prerequisites and migration guide](../ingress-migration.md).

The referenced IngressClass must exist and be discoverable by Traefik before applying the updated Ingress. The guide includes an optional class manifest, verification steps, and rollback instructions.
