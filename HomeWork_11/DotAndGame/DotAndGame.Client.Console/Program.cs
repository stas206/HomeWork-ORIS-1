using System.Net.Sockets;

string host = "127.0.0.1";
int port = 8888;
using TcpClient client = new TcpClient();
object _consoleLock = new();

using var cts = new CancellationTokenSource();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

Console.Write("Введите свое имя: ");
string? userName = null;

while (!cts.Token.IsCancellationRequested)
{
    string? input = Console.ReadLine();

    if (cts.Token.IsCancellationRequested || input is null)
    {
        Console.WriteLine("Ввод имени прерван");
        return;
    }

    if (string.IsNullOrWhiteSpace(input))
    {
        Console.WriteLine("Имя не может быть пустым или состоять только из пробелов");
        continue;
    }

    userName = input.Trim();
    break;
}
Console.WriteLine($"Добро пожаловать, {userName}");
StreamReader? Reader = null;
StreamWriter? Writer = null;

try
{
    await client.ConnectAsync(host, port, cts.Token); 
    Reader = new StreamReader(client.GetStream());
    Writer = new StreamWriter(client.GetStream()) { AutoFlush = true };

    Task receiveTask = ReceiveMessageAsync(Reader, cts);
    try
    {
        await SendMessageAsync(Writer, cts);
    }
    finally
    {
        await cts.CancelAsync();
        try
        {
            await receiveTask;
        }
        catch (OperationCanceledException)
        {
        }

        try
        {
            Writer?.Close();
        }
        catch
        {
        }

        try
        {
            Reader?.Close();
        }
        catch
        {
        }
    }
}
catch (Exception ex)
{
    Console.WriteLine(ex.Message);
}

async Task SendMessageAsync(StreamWriter writer, CancellationTokenSource cts)
{
    await writer.WriteLineAsync(userName);
    await writer.FlushAsync();
    Console.WriteLine("Для отправки сообщений введите сообщение и нажмите Enter");
    while (!cts.Token.IsCancellationRequested)
    {
        string? message = Console.ReadLine();

        if (cts.Token.IsCancellationRequested || message is null)
        {
            break;
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            continue;
        }

        try
        {
            await writer.WriteLineAsync(message);
            await writer.FlushAsync();
        }
        catch (OperationCanceledException)
        {
            break;
        }
        catch (Exception ex)
        {
            Print($"Ошибка отправки: {ex.Message}");
            await cts.CancelAsync();
            break;
        }
    }
}

async Task ReceiveMessageAsync(StreamReader reader, CancellationTokenSource cts)
{
    while (!cts.Token.IsCancellationRequested)
    {
        string? message;

        try
        {
            message = await reader.ReadLineAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            break;
        }
        catch (Exception ex)
        {
            if (!cts.Token.IsCancellationRequested)
            {
                Print($"Ошибка при получении сообщений: {ex.Message}");
                await cts.CancelAsync();
            }
            break;
        }

        if (message is null)
        {
            if (!cts.Token.IsCancellationRequested)
            {
                Print("Сервер закрыл соединение");
                await cts.CancelAsync();
            }
            break;
        }

        if (string.IsNullOrEmpty(message))
        {
            continue;
        }
        Print(message);
    }
}

void Print(string message)
{
    lock (_consoleLock)
    {
        Console.WriteLine(message);
    }
}