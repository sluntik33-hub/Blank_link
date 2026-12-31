using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace BlankLink.Client;

// Messages can appear in screenshots sent to support. Do not copy exception
// text, local paths, account names, server response bodies or signed URLs.
internal static class ClientError
{
    internal static string Describe(Exception error, bool update = false)
    {
        string reason = error switch
        {
            OperationCanceledException or TimeoutException => "Время ожидания истекло. Попробуйте ещё раз.",
            HttpRequestException { StatusCode: { } status } => $"Сервер вернул HTTP {(int)status}. Повторите попытку позже.",
            HttpRequestException => "Проверьте подключение к интернету и доступ к GitHub.",
            InvalidDataException or JsonException or CryptographicException when update =>
                "Не удалось проверить выпуск. Скачайте обновление заново через настройки.",
            InvalidDataException => "Не удалось прочитать данные приложения. Распакуйте клиент заново.",
            UnauthorizedAccessException or Win32Exception { NativeErrorCode: 5 } =>
                "Windows отказала в доступе. Проверьте права на папку приложения и профиль Windows.",
            IOException io when (io.HResult & 0xFFFF) is 39 or 112 => "Освободите место на диске и повторите попытку.",
            IOException io when (io.HResult & 0xFFFF) is 32 or 33 => "Файл занят. Закройте другие копии программы и повторите попытку.",
            IOException => "Проверьте доступ к файлам и свободное место на диске.",
            CryptographicException => "Не удалось прочитать сохранённый вход. Проверьте профиль Windows.",
            _ => update ? "Не удалось завершить обновление. Повторите попытку." : "Не удалось запустить приложение. Повторите попытку."
        };
        int code = error is Win32Exception native ? native.NativeErrorCode : error.HResult;
        return $"{reason}\nКод ошибки 0x{code:X8}";
    }
}
