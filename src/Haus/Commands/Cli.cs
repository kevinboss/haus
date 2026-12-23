using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;
using System.CommandLine.StaticCompletions;
using System.Globalization;
using Haus.Output;
using Microsoft.Extensions.DependencyInjection;

namespace Haus.Commands;

/// <summary>Builds commands from their options and runs the command line.</summary>
public static class Cli
{
    /// <summary>The exit code of a command line that does not parse or validate.</summary>
    public const int UsageError = 255;

    /// <summary>
    /// A command that binds its settings with <paramref name="bind"/>, validates them and runs
    /// <typeparamref name="TCommand"/>, created with its dependencies from
    /// <paramref name="services"/>.
    /// </summary>
    public static Command Define<TCommand, TSettings>(
        IServiceProvider services,
        string name,
        string description,
        Func<ParseResult, TSettings> bind,
        params Symbol[] symbols
    )
        where TCommand : CliCommand<TSettings>
        where TSettings : HausSettings
    {
        var command = new Command(name, description);
        foreach (var symbol in symbols)
        {
            if (symbol is Option option)
                command.Options.Add(option);
            else if (symbol is Argument argument)
                command.Arguments.Add(argument);
        }

        command.SetAction(
            (result, cancellationToken) =>
                RunAsync<TCommand, TSettings>(services, bind, result, cancellationToken)
        );
        return command;
    }

    private static async Task<int> RunAsync<TCommand, TSettings>(
        IServiceProvider services,
        Func<ParseResult, TSettings> bind,
        ParseResult result,
        CancellationToken cancellationToken
    )
        where TCommand : CliCommand<TSettings>
        where TSettings : HausSettings
    {
        try
        {
            var settings = (TSettings)bind(result).WithOutput(result);
            var error =
                settings.Json && settings.Porcelain
                    ? "Pass either --json or --porcelain, not both."
                    : settings.Validate();
            if (error is not null)
            {
                OutputHelper.WriteError(settings, error);
                return UsageError;
            }

            return await ActivatorUtilities
                .CreateInstance<TCommand>(services)
                .ExecuteAsync(settings, cancellationToken);
        }
        catch (Exception ex)
        {
            OutputHelper.WriteError(result.GetValue(OutputOptions.Json), FailureMessage.For(ex));
            return 1;
        }
    }

    /// <summary>
    /// Limits <paramref name="option"/> to <paramref name="values"/>, which help and shell
    /// completion then offer.
    /// </summary>
    public static Option<T> OneOf<T>(Option<T> option, params string[] values)
    {
        option.CompletionSources.Add(values);
        option.Validators.Add(result =>
        {
            foreach (var token in result.Tokens.Where(t => !values.Contains(t.Value)))
                result.AddError($"{option.Name} must be one of: {string.Join(", ", values)}.");
        });
        return option;
    }

    /// <summary>
    /// Parses a number with a dot for decimals and no thousands separators, so that a decimal
    /// comma such as 1,5 is an error rather than 15.
    /// </summary>
    public static double? Number(ArgumentResult result)
    {
        if (result.Tokens is not [var token])
            return null;
        if (
            double.TryParse(
                token.Value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var value
            ) && double.IsFinite(value)
        )
            return value;
        var name = result.Parent is OptionResult option ? option.Option.Name : result.Argument.Name;
        result.AddError($"{name} takes a number like 1.5, not '{token.Value}'.");
        return null;
    }

    /// <inheritdoc cref="Number"/>
    public static double RequiredNumber(ArgumentResult result) => Number(result) ?? 0;

    /// <summary>
    /// Parses a whole number without thousands separators, and names the option when the
    /// value is not one.
    /// </summary>
    public static int? WholeNumber(ArgumentResult result)
    {
        if (result.Tokens is not [var token])
            return null;
        if (
            int.TryParse(
                token.Value,
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out var value
            )
        )
            return value;
        var name = result.Parent is OptionResult option ? option.Option.Name : result.Argument.Name;
        result.AddError($"{name} takes a whole number like 5, not '{token.Value}'.");
        return null;
    }

    private static readonly ParserConfiguration Parsing = new()
    {
        // A value such as "@work" would otherwise be read as the name of a file of arguments.
        ResponseFileTokenReplacer = null,
    };

    public static ParseResult Parse(Command root, IReadOnlyList<string> args) =>
        root.Parse(args, Parsing);

    public static async Task<int> InvokeAsync(ParseResult result)
    {
        var errors = Errors(result);
        if (errors.Count == 0)
            return IsCompletionScript(result)
                ? WriteCompletionScript(result, Console.Out)
                : await result.InvokeAsync();

        var json = result.GetValue(OutputOptions.Json);
        if (json)
        {
            OutputHelper.WriteError(json, string.Join(" ", errors));
            return UsageError;
        }

        foreach (var error in errors)
            OutputHelper.WriteError(json, error);

        if (result.Action is ParseErrorAction parseError)
        {
            // Its own error lines are replaced by the ones above, and the help it prints by
            // default would bury them. What is left are its "did you mean" suggestions, and
            // for a group of commands called without one, the list of its commands.
            parseError.ShowHelp =
                result.CommandResult.Command is { Action: null } group
                && group.Subcommands.Count > 0
                && result.UnmatchedTokens.Count == 0;
            result.Invoke(
                new InvocationConfiguration { Output = Console.Error, Error = TextWriter.Null }
            );
        }

        return UsageError;
    }

    /// <summary>What keeps the command line from running, or nothing if it can run.</summary>
    internal static IReadOnlyList<string> Errors(ParseResult result) =>
        [.. UnknownOptions(result), .. result.Errors.Select(e => e.Message)];

    // System.CommandLine gives a token like --bogus to an argument that still takes a value
    // instead of reporting it as an unknown option. An option-like token is a value only after `--`.
    private static IEnumerable<string> UnknownOptions(ParseResult result)
    {
        var argumentTokens = result
            .CommandResult.Children.OfType<ArgumentResult>()
            .SelectMany(argument => argument.Tokens)
            .ToHashSet(ReferenceEqualityComparer.Instance);
        return result
            .Tokens.TakeWhile(token => token.Type != TokenType.DoubleDash)
            .Where(token =>
                argumentTokens.Contains(token)
                && token.Value is ['-', var next, ..]
                && !char.IsDigit(next)
            )
            .Select(token => $"Unrecognized command or argument '{token.Value}'.");
    }

    private static bool IsCompletionScript(ParseResult result) =>
        result.CommandResult.Command.Parents.OfType<CompletionsCommandDefinition>().Any();

    // StaticCompletions writes some lines of its scripts with CRLF, which zsh fails to parse
    // and bash runs as part of the command.
    internal static int WriteCompletionScript(ParseResult result, TextWriter output)
    {
        using var script = new StringWriter();
        var exitCode = result.Invoke(new InvocationConfiguration { Output = script });
        output.Write(script.ToString().ReplaceLineEndings("\n"));
        return exitCode;
    }
}
