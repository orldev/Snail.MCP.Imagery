using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Configuration;
using Snail.MCP.Imagery.Tools;
using Snail.Sdk.Mcp.Hosting;
using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Extensions;

/// <summary>What the server says about itself and which tools it offers, the same over every transport.</summary>
public static class ServerRegistration
{
    /// <summary>The words a client shows the model before any tool: what the server is for, where to start, and how it answers.</summary>
    public const string Instructions =
        """
        Draws pictures and takes backgrounds away on a Mac of your own: the work goes to the Imagery server, where every
        project's work waits in one line, and the pictures come back as files on this machine. imagery_generate draws
        from words, imagery_remove_background cuts the subject or the things in boxes out of a picture, imagery_models
        says which models there are, what for and who uses them, imagery_model_install and imagery_model_remove bring
        models in and out, imagery_diagnose says whether the server behind answers; start with it when something fails.

        Drawing, cutting and installing are jobs: they answer within the wait with the result, or with the running job to read as
        a resource job://imagery/<kind>/<id>. Look at the small copies in the answer before you call a picture good.

        Every answer is JSON with an ok flag, and a failed call is also flagged isError. When ok is false, read error
        and hint and fix the call instead of retrying it verbatim; type names the failure: arguments, notConfigured,
        unreachable, unauthorized, forbidden, notInstalled, inUse, conflict, noSpace, tooMany, engine, timeout, interrupted,
        nothingFound, notSaved, notFound, internal.
        """;

    /// <summary>The server's name, version and instructions.</summary>
    public static void Describe(McpServerOptions server)
    {
        server.ServerInfo = ServerIdentity.Of(typeof(ServerRegistration).Assembly);
        server.ServerInstructions = Instructions;
    }

    extension(IMcpServerBuilder builder)
    {
        /// <summary>Every tool of the server; a native build keeps the methods of the classes named here.</summary>
        /// <remarks>The jobs of the server beside its tools: a drawing, a cutout and an installation are jobs a client reads or awaits as a resource.</remarks>
        public IMcpServerBuilder WithServerTools() =>
            builder
                .WithTools<DiagnosticsTools>()
                .WithTools<PictureTools>(ToolJson.Options(ImageryToolJson.Default))
                .WithTools<CutoutTools>(ToolJson.Options(ImageryToolJson.Default))
                .WithTools<ModelTools>(ToolJson.Options(ImageryToolJson.Default))
                .WithJobs(ImagerySettings.Name);
    }
}
