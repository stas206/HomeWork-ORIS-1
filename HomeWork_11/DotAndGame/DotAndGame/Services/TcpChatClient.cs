using System.Net.Sockets;

namespace DotAndGame.Services;

public sealed class TcpChatClient : IDisposable
{
    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private CancellationTokenSource? _cts;
    private bool _isDisposed;

    public event Action<string>? MessageReceived;

    public async Task ConnectAsync(string host, int port, string userName)
    {
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Не указан адрес сервера.", nameof(host));
        if (port <= 0)
            throw new ArgumentOutOfRangeException(nameof(port), "Некорректный порт.");
        if (string.IsNullOrWhiteSpace(userName))
            throw new ArgumentException("Имя пользователя не может быть пустым.", nameof(userName));

        Close();
        _isDisposed = false;

        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(host, port);

            var stream = client.GetStream();
            var reader = new StreamReader(stream);
            var writer = new StreamWriter(stream) { AutoFlush = true };
            var cts = new CancellationTokenSource();

            await writer.WriteLineAsync(userName.Trim());

            _client = client;
            _reader = reader;
            _writer = writer;
            _cts = cts;

            _ = ReceiveLoopAsync(reader, cts.Token);
        }
        catch (Exception ex)
        {
            client.Dispose();
            throw new IOException($"Ошибка подключения к серверу: {ex.Message}", ex);
        }
    }

    public async Task SendMessageAsync(string message)
    {
        if (_writer is null || _client is not { Connected: true })
            throw new InvalidOperationException("Нет подключения к серверу.");

        if (string.IsNullOrWhiteSpace(message))
            return;

        try
        {
            await _writer.WriteLineAsync(message.Trim());
        }
        catch (Exception ex)
        {
            Close();
            MessageReceived?.Invoke("Соединение с сервером прервано");
            throw new IOException($"Ошибка отправки сообщения: {ex.Message}", ex);
        }
    }

    private async Task ReceiveLoopAsync(StreamReader reader, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(token);

                if (line is null)
                {
                    if (!token.IsCancellationRequested)
                    {
                        Close();
                        MessageReceived?.Invoke("Сервер закрыл соединение");
                    }
                    break;
                }

                if (!string.IsNullOrWhiteSpace(line) && !token.IsCancellationRequested)
                {
                    MessageReceived?.Invoke(line);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception)
        {
            if (!token.IsCancellationRequested)
            {
                Close();
                MessageReceived?.Invoke("Соединение с сервером прервано");
            }
        }
    }

    public void Close()
    {
        var cts = _cts;
        _cts = null;

        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            try { cts.Dispose(); } catch { }
        }

        try { _writer?.Dispose(); } catch { }
        try { _reader?.Dispose(); } catch { }
        try { _client?.Close(); } catch { }
        try { _client?.Dispose(); } catch { }

        _writer = null;
        _reader = null;
        _client = null;
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        Close();
    }
}