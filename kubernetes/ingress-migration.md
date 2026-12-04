# Traefik IngressClass prerequisites and migration

This guide applies to the five Kubernetes `Ingress` manifests in `pro/ingress/` and the demo manifest in `demo/ingress/`. The `standard/ingress/` manifests use Traefik `IngressRoute` resources and are outside the scope of this migration.

The legacy `kubernetes.io/ingress.class: traefik` annotation identifies a controller directly. The replacement, `spec.ingressClassName: traefik`, references an `IngressClass` resource named `traefik`. Installing Traefik alone does not guarantee that this resource exists. Without a matching class that Traefik can discover, the new Ingress configuration can be ignored, causing requests to return 404.

## Prerequisites

Before applying manifests that use `ingressClassName`, check the target cluster:

```sh
kubectl get ingressclass
kubectl get ingressclass traefik -o yaml
```

The selected class must have `spec.controller: traefik.io/ingress-controller`. If your installation uses a different class name, use that name in `spec.ingressClassName` in every applicable Ingress manifest. If Traefik has an explicit `providers.kubernetesIngress.ingressClass` filter, ensure it accepts the selected class.

If the class is missing, have the cluster administrator create it, preferably through the existing Traefik installation or Helm configuration. For an installation without a managed class, the following is an optional manifest to save as `traefik-ingressclass.yaml`:

```yaml
apiVersion: networking.k8s.io/v1
kind: IngressClass
metadata:
  name: traefik
spec:
  controller: traefik.io/ingress-controller
```

```sh
kubectl apply -f traefik-ingressclass.yaml
```

`IngressClass` is cluster-scoped: do not add a namespace. Reuse an existing suitable class rather than overwriting one managed by Helm or another administrator. It does not need to be the default class because these Ingress manifests reference it explicitly.

Traefik must also have cluster-scoped RBAC permissions to `get`, `list`, and `watch` `ingressclasses` in the `networking.k8s.io` API group. Ensure class discovery is enabled: depending on the Traefik version, `providers.kubernetesIngress.disableIngressClassLookup` or `providers.kubernetesIngress.disableClusterScopeResources` must not disable it. Review these settings with the owner of the controller, especially when it serves other applications.

## Environments without IngressClass discovery

If your cluster intentionally prevents Traefik from discovering IngressClasses, retain the legacy annotation and omit `spec.ingressClassName`, provided your Traefik version supports annotation-based selection. Migrating to the new field requires enabling class discovery and providing the referenced class. Removing both selectors is not an equivalent workaround because it depends on how controllers handle unclassified Ingresses.

See the [Kubernetes Ingress API reference](https://kubernetes.io/docs/reference/kubernetes-api/networking/ingress-v1/) and the [Traefik Kubernetes Ingress provider documentation](https://doc.traefik.io/traefik/reference/install-configuration/providers/kubernetes/kubernetes-ingress/) for the class and controller settings.
