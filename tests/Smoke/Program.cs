using var client = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:8080") };
if (!(await client.GetStringAsync("/")).Contains("<auto-tube>"))
    throw new Exception("Web shell missing");
await client.GetStringAsync("/health/ready");
