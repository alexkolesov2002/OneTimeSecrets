using System.Diagnostics;
using System.Net.Http;
using System.Text;

namespace OneTimeSecrets.Docker;

/// <summary>
/// Проект-лаунчер Docker Compose: запускает стек (SQL Server + API) из IDE или командной строки,
/// ждёт готовности API и открывает Swagger UI.<c>start.ps1</c>.
/// </summary>
internal static class Program
{
    private const string ComposeFileName = "docker-compose.yml";
    private const string DockerfileName = "Dockerfile";
    private const string SwaggerUrl = "http://localhost:5080/swagger";
    private const string ReadyUrl = "http://localhost:5080/health/ready";
    private const int ExitCodeError = 1;

    private static async Task<int> Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
        }

        var options = LaunchOptions.Parse(args);
        if (options.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        try
        {
            var root = FindRepositoryRoot();
            Console.WriteLine($"Папка проекта: {root}");

            if (options.Down)
            {
                Console.WriteLine("Останавливаю контейнеры (SQL Server + API)...");
                var downCode = await RunComposeAsync(root, ["compose", "down"]).ConfigureAwait(false);
                if (downCode != 0)
                {
                    Console.Error.WriteLine("Не удалось остановить контейнеры. Проверьте, что Docker Desktop запущен.");
                    return downCode;
                }

                Console.WriteLine("Контейнеры остановлены. Данные SQL Server сохранены (том sqlserver-data).");
                return 0;
            }

            if (options.Clean)
            {
                Console.WriteLine("Очищаю стек: docker compose down -v (данные SQL Server будут удалены)...");
                var cleanCode = await RunComposeAsync(root, ["compose", "down", "-v"]).ConfigureAwait(false);
                if (cleanCode != 0)
                {
                    Console.Error.WriteLine("Не удалось остановить/очистить контейнеры. Проверьте, что Docker Desktop запущен.");
                    return cleanCode;
                }
            }

            var upArguments = new List<string> { "compose", "up" };
            if (!options.NoBuild)
            {
                upArguments.Add("--build");
            }

            upArguments.Add("-d");

            Console.WriteLine("Поднимаю контейнеры (SQL Server + API)...");
            var upCode = await RunComposeAsync(root, upArguments).ConfigureAwait(false);
            if (upCode != 0)
            {
                Console.Error.WriteLine("Не удалось запустить контейнеры. Проверьте, что Docker Desktop запущен.");
                return upCode;
            }

            Console.WriteLine("Ожидаю готовности API...");
            if (!await WaitForReadyAsync(options.TimeoutSeconds).ConfigureAwait(false))
            {
                Console.Error.WriteLine(
                    $"API не ответил за {options.TimeoutSeconds} с. Логи: docker compose logs api");
                return ExitCodeError;
            }

            Console.WriteLine();
            Console.WriteLine("Готово!");
            Console.WriteLine($"Swagger UI: {SwaggerUrl}");
            Console.WriteLine("Health:     http://localhost:5080/health/live");
            Console.WriteLine("Остановка:  dotnet run --project deploy/OneTimeSecrets.Docker -- --down  (или stop.cmd)");
            Console.WriteLine("Очистка:    dotnet run --project deploy/OneTimeSecrets.Docker -- --clean  (или docker compose down -v)");

            if (!options.NoBrowser)
            {
                TryOpenBrowser(SwaggerUrl);
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка: {ex.Message}");
            return ExitCodeError;
        }
    }

    private static string FindRepositoryRoot()
    {
        foreach (var startDirectory in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, ComposeFileName)) &&
                    File.Exists(Path.Combine(directory.FullName, DockerfileName)))
                {
                    return directory.FullName;
                }
            }
        }

        throw new InvalidOperationException(
            $"Не найдена папка проекта с {ComposeFileName} и {DockerfileName}. Запустите проект из репозитория.");
    }

    private static async Task<int> RunComposeAsync(string workingDirectory, IReadOnlyList<string> arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "docker",
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        process.OutputDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
            {
                Console.WriteLine(eventArgs.Data);
            }
        };
        process.ErrorDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data is not null)
            {
                Console.Error.WriteLine(eventArgs.Data);
            }
        };

        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("Не удалось запустить процесс docker.");
            }
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException(
                "Не найдена команда `docker`. Установите Docker Desktop и убедитесь, что `docker` доступна в PATH.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync().ConfigureAwait(false);
        return process.ExitCode;
    }

    private static async Task<bool> WaitForReadyAsync(int timeoutSeconds)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var response = await client.GetAsync(ReadyUrl).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return true;
                }
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException)
            {
            }

            await Task.Delay(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        }

        return false;
    }

    private static void TryOpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception)
        {
            Console.WriteLine($"Не удалось открыть браузер автоматически — откройте вручную: {url}");
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine("OneTimeSecrets.Docker — запуск Docker Compose (SQL Server 2022 + API) из IDE или консоли.");
        Console.WriteLine();
        Console.WriteLine("Использование:");
        Console.WriteLine("  dotnet run --project deploy/OneTimeSecrets.Docker [параметры]");
        Console.WriteLine();
        Console.WriteLine("Параметры:");
        Console.WriteLine("  (без параметров)  docker compose up --build -d, ожидание /health/ready, открытие Swagger UI");
        Console.WriteLine("  --no-build        не пересобирать образы (docker compose up -d без --build)");
        Console.WriteLine("  --no-browser      не открывать браузер автоматически");
        Console.WriteLine("  --timeout <сек>   сколько ждать готовности API (по умолчанию 180)");
        Console.WriteLine("  --down            остановить контейнеры (docker compose down), данные SQL Server сохраняются");
        Console.WriteLine("  --clean           удалить контейнеры и данные (docker compose down -v), затем запустить стек заново");
        Console.WriteLine("  --help, -h        показать эту справку");
        Console.WriteLine();
        Console.WriteLine("Примеры:");
        Console.WriteLine("  dotnet run --project deploy/OneTimeSecrets.Docker");
        Console.WriteLine("  dotnet run --project deploy/OneTimeSecrets.Docker -- --no-build --no-browser");
        Console.WriteLine("  dotnet run --project deploy/OneTimeSecrets.Docker -- --down");
    }

    /// <summary>
    /// Разобранные параметры командной строки лаунчера.
    /// </summary>
    private sealed class LaunchOptions
    {
        public bool Down { get; private set; }

        public bool Clean { get; private set; }

        public bool NoBuild { get; private set; }

        public bool NoBrowser { get; private set; }

        public bool ShowHelp { get; private set; }

        public int TimeoutSeconds { get; private set; } = 180;

        public static LaunchOptions Parse(string[] args)
        {
            var options = new LaunchOptions();

            for (var index = 0; index < args.Length; index++)
            {
                switch (args[index])
                {
                    case "--down":
                        options.Down = true;
                        break;
                    case "--clean":
                        options.Clean = true;
                        break;
                    case "--no-build":
                        options.NoBuild = true;
                        break;
                    case "--no-browser":
                        options.NoBrowser = true;
                        break;
                    case "--help":
                    case "-h":
                        options.ShowHelp = true;
                        break;
                    case "--timeout":
                        if (index + 1 >= args.Length || !int.TryParse(args[index + 1], out var timeout) || timeout < 10)
                        {
                            throw new ArgumentException("После --timeout укажите целое число секунд (не меньше 10).");
                        }

                        options.TimeoutSeconds = timeout;
                        index++;
                        break;
                    default:
                        throw new ArgumentException($"Неизвестный параметр: {args[index]}. Справка: --help.");
                }
            }

            if (options.Down && options.Clean)
            {
                throw new ArgumentException("Нельзя одновременно указать --down и --clean.");
            }

            return options;
        }
    }
}
