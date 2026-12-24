using Domain.Resources;

namespace Domain.Policies;

public static class PolicyHelper
{
    public static bool CanGrant(PolicyStatement[] caller, PolicyStatement[] requested)
    {
        // Reject the entire request if any statement exceeds the caller's permissions.
        return requested.All(CanGrantStatement);

        bool CanGrantStatement(PolicyStatement grant)
        {
            // Service tokens accept only Allow statements.
            if (grant?.Effect != EffectType.Allow)
            {
                return false;
            }

            // IsMatch treats the All resource type as unconditional, even with empty lists.
            if (grant.ResourceType == ResourceTypes.All)
            {
                return CanGrantPermission("*", "*");
            }

            // Reject malformed entries before comparing resource patterns.
            if (grant.Actions == null || grant.Resources == null ||
                grant.Actions.Any(string.IsNullOrWhiteSpace) ||
                grant.Resources.Any(r => string.IsNullOrWhiteSpace(r) || r.Contains('\n')))
            {
                return false;
            }

            // Each action applies to every resource in the statement.
            return grant.Resources.SelectMany(RNMatcher.TagAlternatives)
                .All(resource => grant.Actions.All(action => CanGrantPermission(action, resource)));
        }

        bool CanGrantPermission(string action, string resource)
        {
            // Deny by default until a caller Allow covers the entire requested scope.
            var allowed = false;
            foreach (var statement in caller)
            {
                // The All resource type matches every action and resource regardless of the lists.
                var all = statement.ResourceType == ResourceTypes.All;
                var matchesAction = all || statement.Actions.Contains("*") || statement.Actions.Contains(action);

                // Keep checking after a matching Allow because a later Deny takes precedence.
                if (statement.Effect == EffectType.Allow)
                {
                    allowed |= all || matchesAction && statement.Resources.Any(rn => RNMatcher.Covers(rn, resource));
                }
                // Any overlap blocks the grant. A requested "*" includes every denied action.
                else if (all || (matchesAction || action == "*") &&
                         statement.Resources.Any(rn => RNMatcher.MayOverlap(rn, resource)))
                {
                    return false;
                }
            }

            return allowed;
        }
    }

    public static bool IsMatch(PolicyStatement statement, string resourceRN, string permission)
    {
        if (statement.ResourceType == ResourceTypes.All)
        {
            return true;
        }

        return statement.Actions.Any(act => act == "*" || act == permission) &&
               statement.Resources.Any(pattern => RNMatcher.IsMatch(resourceRN, pattern));
    }

    public static bool IsAllowed(PolicyStatement[] statements, string resourceRN, string permission)
    {
        if (string.IsNullOrWhiteSpace(resourceRN))
        {
            return false;
        }

        var matchedStatements = statements
            .Where(statement => IsMatch(statement, resourceRN, permission))
            .ToArray();

        // no matched statements
        if (matchedStatements.Length == 0)
        {
            return false;
        }

        return matchedStatements.All(x => x.Effect == EffectType.Allow);
    }
}
