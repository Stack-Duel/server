using StackDuel.Application.ExecutionEngine;
using System.Text.Json;

namespace StackDuel.Infrastructure.ExecutionEngine.CodeTemplates;

internal sealed class TypeScriptCodeTemplateStrategy : ICodeTemplateStrategy
{
    public string LanguageName => "TypeScript";

    public IReadOnlySet<string> MaterializedValueTypes => JavaScriptStructures.ValueTypes;

    public string Render(CodeTemplateContext context)
    {
        string argTypes = JsonSerializer.Serialize(context.Inputs.Select(input => input.ValueType));
        string outputType = JsonSerializer.Serialize(context.OutputValueType ?? "");

        return $$"""
            declare const process: {
                stdin: { on(event: "data", listener: (data: any) => void): void };
                stdout: { write(chunk: string): void };
            };

            {{JavaScriptStructures.Source}}

            {{context.UserCode}}

            process.stdin.on("data", (data: any) => {
                const __argTypes: string[] = {{argTypes}};
                const __outputType: string = {{outputType}};
                const args: any[] = JSON.parse(data.toString().trim()).map((arg: any, index: number) =>
                    (__materialize as any)(arg, __argTypes[index])
                );
                const result = (__dematerialize as any)(({{context.FunctionName}} as any)(...args), __outputType);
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