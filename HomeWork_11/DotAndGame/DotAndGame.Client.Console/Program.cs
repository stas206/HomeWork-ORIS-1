using System.Net.Sockets;

string host = "127.0.0.1";
int port = 8888;

using TcpClient client = new TcpClient();

object consoleLock = new();

using var cts = new CancellationTokenSource();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

Console.Write("Введите свое имя: ");

string? userName = Console.ReadLine();

while (string.IsNullOrWhiteSpace(userName))
{
    Console.WriteLine("Имя не может быть пустым.");
    Console.Write("Введите свое имя: ");
    userName = Console.ReadLine();
}

userName = userName.Trim();

Console.WriteLine($"Добро пожаловать, {userName}");

try
{
    await client.ConnectAsync(host, port, cts.Token);

    using NetworkStream stream = client.GetStream();

    using StreamReader reader = new StreamReader(stream);

    using StreamWriter writer = new StreamWriter(stream)
    {
        AutoFlush = true
    };

    await writer.WriteLineAsync(userName);
    
    Task receiveTask = ReceiveMessageAsync(reader, cts);

    try
    {
        await SendMessageAsync(writer, cts);
    }
    finally
    {
        await cts.CancelAsync();

        client.Close();

        try
        {
            await receiveTask;
        }
        catch (OperationCanceledException)
        {
        }
    }
}
catch (Exception ex)
{
    Print($"Ошибка: {ex.Message}");
}

async Task SendMessageAsync(
    StreamWriter writer,
    CancellationTokenSource cts)
{
    Console.WriteLine(
        "Введите сообщение и нажмите Enter. Для выхода нажмите Ctrl+C.");

    while (!cts.Token.IsCancellationRequested)
    {
        string? message = Console.ReadLine();

        if (cts.Token.IsCancellationRequested || message is null)
            break;

        if (string.IsNullOrWhiteSpace(message))
            continue;

        try
        {
            await writer.WriteLineAsync(message);
        }
        catch (Exception ex)
        {
            Print($"Ошибка отправки: {ex.Message}");
            await cts.CancelAsync();
            break;
        }
    }
}

async Task ReceiveMessageAsync(
    StreamReader reader,
    CancellationTokenSource cts)
{
    try
    {
        while (!cts.Token.IsCancellationRequested)
        {
            string? message = await reader.ReadLineAsync(cts.Token);

            if (message is null)
            {
                Print("Сервер закрыл соединение.");
                await cts.CancelAsync();
                break;
            }

            if (!string.IsNullOrWhiteSpace(message))
            {
                Print(message);
            }
        }
    }
    catch (OperationCanceledException)
    {
    }
    catch (Exception ex)
    {
        if (!cts.Token.IsCancellationRequested)
        {
            Print($"Ошибка получения сообщений: {ex.Message}");
            await cts.CancelAsync();
        }
    }
}

void Print(string message)
{
    lock (consoleLock)
    {
        Console.WriteLine(message);
    }
}
