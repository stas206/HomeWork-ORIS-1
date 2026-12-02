using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

ServerObject server = new ServerObject();
await server.ListenAsync();

class ServerObject
{
    private TcpListener tcpListener =
        new TcpListener(IPAddress.Any, 8888);

    private ConcurrentDictionary<string, ClientObject> clients = new();

    protected internal void RemoveConnection(string id)
    {
        if (clients.TryRemove(id, out ClientObject? client))
        {
            client.Close();
        }
    }

    protected internal async Task ListenAsync()
    {
        try
        {
            tcpListener.Start();

            Console.WriteLine("Сервер запущен. Ожидание подключений...");

            while (true)
            {
                TcpClient tcpClient =
                    await tcpListener.AcceptTcpClientAsync();

                ClientObject clientObject =
                    new ClientObject(tcpClient, this);

                clients.TryAdd(clientObject.Id, clientObject);

                _ = clientObject.ProcessAsync();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }
        finally
        {
            Disconnect();
        }
    }

    protected internal async Task BroadcastMessageAsync(string message)
    {
        foreach (var client in clients.Values.ToList())
        {
            try
            {
                await client.SendAsync(message);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                RemoveConnection(client.Id);
            }
        }
    }

    protected internal void Disconnect()
    {
        foreach (var client in clients.Values.ToList())
        {
            RemoveConnection(client.Id);
        }

        tcpListener.Stop();
    }
}

class ClientObject
{
    protected internal string Id { get; } =
        Guid.NewGuid().ToString();

    private TcpClient client;
    private ServerObject server;

    private SemaphoreSlim sendLock = new(1, 1);

    protected internal StreamWriter Writer { get; }
    protected internal StreamReader Reader { get; }

    private string? UserName;

    public ClientObject(TcpClient tcpClient, ServerObject serverObject)
    {
        client = tcpClient;
        server = serverObject;

        var stream = client.GetStream();

        Reader = new StreamReader(stream);
        Writer = new StreamWriter(stream)
        {
            AutoFlush = true
        };
    }

    public async Task SendAsync(string message)
    {
        await sendLock.WaitAsync();

        try
        {
            await Writer.WriteLineAsync(message);
        }
        finally
        {
            sendLock.Release();
        }
    }

    public async Task ProcessAsync()
    {
        try
        {
            UserName = await Reader.ReadLineAsync();

            if (string.IsNullOrWhiteSpace(UserName))
                return;

            UserName = UserName.Trim();

            string message = $"{UserName} вошел в чат";

            Console.WriteLine(message);

            await server.BroadcastMessageAsync(message);

            while (true)
            {
                string? text = await Reader.ReadLineAsync();

                if (text == null)
                    break;

                if (string.IsNullOrWhiteSpace(text))
                    continue;

                message = $"{UserName}: {text}";

                Console.WriteLine(message);

                await server.BroadcastMessageAsync(message);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Ошибка клиента: {ex.Message}");
        }
        finally
        {
            server.RemoveConnection(Id);

            if (!string.IsNullOrWhiteSpace(UserName))
            {
                string message = $"{UserName} покинул чат";

                Console.WriteLine(message);

                await server.BroadcastMessageAsync(message);
            }
        }
    }

    protected internal void Close()
    {
        try { client.Close(); } catch { }
        try { Writer.Dispose(); } catch { }
        try { Reader.Dispose(); } catch { }
    }
}
