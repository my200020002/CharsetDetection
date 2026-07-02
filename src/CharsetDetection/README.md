# ChartsetDetection

使用MiniMax 转换 python detect 包

# 用法

``` csharp
        const string text = "这是一个简体中文的测试样本,用于验证编码检测器能正确识别 GB2312 / GBK 编码的字节流。";
        byte[] bytes = gb.GetBytes(text);
        IReadOnlyList<EncodingResult> results = CharsetDetector.DetectAll(bytes);
        Assert.NotEmpty(results);

        EncodingResult result = CharsetDetector.Detect(bytes);

        byte[] bytes = Encoding.UTF8.GetBytes("Hello, world! café résumé.");
        using var detector = new UniversalDetector();
        detector.Feed(bytes);
        EncodingResult result = detector.Close();
	
```

# License

0BSD
