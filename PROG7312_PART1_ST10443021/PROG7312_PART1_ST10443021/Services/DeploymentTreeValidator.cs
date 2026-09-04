using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services
{
    public sealed record ValidationIssue(string NodePath, string Reason);

    /// <summary>
    /// Recursively validates a nested electrical deployment tree, e.g.
    ///   Substation A -> Main DB -> Inverter Array 01 -> MPPT Tracker 04
    ///
    /// Rule enforced at every level: the sum of a node's own load plus all of its
    /// children's loads must never exceed that node's breaker capacity. Because the
    /// hierarchy can be arbitrarily deep (sub-zones within sub-zones), recursion is
    /// the natural fit - each call only has to reason about "this node and its
    /// direct children", and trusts the recursive call to have already validated
    /// everything further down the tree (GeeksforGeeks, 2026).
    /// </summary>
    public static class DeploymentTreeValidator
    {
        public static List<ValidationIssue> Validate(DeploymentNode root)
        {
            var issues = new List<ValidationIssue>();
            ValidateNode(root, path: root.Name, issues);
            return issues;
        }

        /// <summary>
        /// Returns the total watt load represented by this node and everything beneath it,
        /// validating along the way. This is the recursive step: the aggregate load of a
        /// node is its own load plus the (already-validated) aggregate load of every child.
        /// </summary>
        private static int ValidateNode(DeploymentNode node, string path, List<ValidationIssue> issues)
        {
            // Base case: a leaf node (e.g. an MPPT Tracker with no children) just returns its own load.
            int aggregateChildLoad = 0;

            foreach (var child in node.Children)
            {
                string childPath = $"{path} -> {child.Name}";
                aggregateChildLoad += ValidateNode(child, childPath, issues); // recursive descent
            }

            int totalLoadAtThisNode = node.CurrentLoadWatts + aggregateChildLoad;

            if (totalLoadAtThisNode > node.BreakerCapacityWatts)
            {
                issues.Add(new ValidationIssue(
                    NodePath: path,
                    Reason: $"Aggregate load {totalLoadAtThisNode}W exceeds breaker capacity " +
                            $"{node.BreakerCapacityWatts}W at '{node.Name}' (own load {node.CurrentLoadWatts}W " +
                            $"+ downstream {aggregateChildLoad}W)."
                ));
            }

            return totalLoadAtThisNode;
        }
    }
}