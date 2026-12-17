using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.Onnx;
using Snail.Imagery.Server.Adapters.Programs;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Extensions;

if (args is [ProcessGroup.Command, .. string[] program] && program.Length > 0)
    return ProcessGroup.Run(program);

if (args is [CutoutProgram.Command, string folder])
    return CutoutProgram.Run(folder);

if (args is [EmbeddingProgram.Command, string batch])
    return EmbeddingProgram.Run(batch);

if (args is [EmbeddingProgram.TextCommand, string words])
    return EmbeddingProgram.RunText(words);

try
{
    WebApplicationOptions options = new() { Args = args, ContentRootPath = AppContext.BaseDirectory };
    WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(options);

    builder.AddSettingsFile();
    builder.Services.AddImageryServer(builder.Configuration);

    WebApplication app = builder.Build();

    app.UseImageryServer();

    await app.RunAsync();

    return 0;
}
catch (OptionsValidationException refused)
{
    foreach (string problem in refused.Failures)
        await Console.Error.WriteLineAsync(problem);

    return 1;
}
catch (StartRefusedException refused)
{
    await Console.Error.WriteLineAsync(refused.Message);

    return 1;
}
