using StackDuel.Domain.TestCaseGeneration.ValueObjects;

namespace StackDuel.Infrastructure.ExecutionEngine.CodeTemplates;

/// <summary>
/// The JavaScript half of structural value types, shared by every JavaScript-family template so
/// a structure is defined once. Adding one here plus a catalog entry is the whole change.
/// </summary>
internal static class JavaScriptStructures
{
    public static IReadOnlySet<string> ValueTypes { get; } =
        new HashSet<string>(StringComparer.Ordinal)
        {
            GenerationValueTypes.LinkedList,
            GenerationValueTypes.BinarySearchTree,
        };

    public const string Source = """
function __insertIntoSearchTree(node, value) {
    if (node === null || node === undefined) {
        return { value, left: null, right: null };
    }
    if (value < node.value) {
        node.left = __insertIntoSearchTree(node.left, value);
    } else if (value > node.value) {
        node.right = __insertIntoSearchTree(node.right, value);
    }
    return node;
}

const __structures = {
    linked_list: {
        build(values) {
            let head = null;
            for (let i = values.length - 1; i >= 0; i--) {
                head = { value: values[i], next: head };
            }
            return head;
        },
        read(head) {
            const values = [];
            const seen = new Set();
            let current = head;
            while (current !== null && current !== undefined) {
                if (seen.has(current)) break;
                seen.add(current);
                values.push(current.value);
                current = current.next;
            }
            return values;
        },
    },
    binary_search_tree: {
        build(values) {
            let root = null;
            for (const value of values) {
                root = __insertIntoSearchTree(root, value);
            }
            return root;
        },
        read(root) {
            const values = [];
            const seen = new Set();
            const walk = (node) => {
                if (node === null || node === undefined || seen.has(node)) return;
                seen.add(node);
                walk(node.left);
                values.push(node.value);
                walk(node.right);
            };
            walk(root);
            return values;
        },
    },
};

function __materialize(value, valueType) {
    const structure = __structures[valueType];
    return structure && Array.isArray(value) ? structure.build(value) : value;
}

function __dematerialize(value, valueType) {
    const structure = __structures[valueType];
    return structure ? structure.read(value) : value;
}
""";
}