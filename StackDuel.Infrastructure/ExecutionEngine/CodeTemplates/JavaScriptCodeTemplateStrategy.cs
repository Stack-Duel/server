using StackDuel.Application.ExecutionEngine;
using System.Text.Json;

namespace StackDuel.Infrastructure.ExecutionEngine.CodeTemplates;

internal sealed class JavaScriptCodeTemplateStrategy : ICodeTemplateStrategy
{
    public string LanguageName => "JavaScript";

    public IReadOnlySet<string> MaterializedValueTypes => JavaScriptStructures.ValueTypes;

    public string Render(CodeTemplateContext context)
    {
        string argTypes = JsonSerializer.Serialize(context.Inputs.Select(input => input.ValueType));
        string outputType = JsonSerializer.Serialize(context.OutputValueType ?? "");

        return $$"""
            {{JavaScriptStructures.Source}}

            {{context.UserCode}}

            process.stdin.on("data", data => {
                const __argTypes = {{argTypes}};
                const __outputType = {{outputType}};
                const args = JSON.parse(data.toString().trim()).map((arg, index) =>
                    __materialize(arg, __argTypes[index])
                );
                const result = __dematerialize({{context.FunctionName}}(...args), __outputType);
                // String(result) coerces via Array.prototype.toString() for arrays —
                // String([1,3]) is "1,3", not "[1,3]" — which never matches the stored
                // JSON-shaped expected output. Strings stay raw/unquoted (matching the
                // stored convention for string-returning problems); everything else is
                // JSON-serialized.
                const output = typeof result === "string" ? result : JSON.stringify(result);
                process.stdout.write(output.trim());
            });
            """;
    }
}