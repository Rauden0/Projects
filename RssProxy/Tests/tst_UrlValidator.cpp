#include "../Server/UrlValidator.h"
#include <QtTest>

class tst_UrlValidator : public QObject
{
    Q_OBJECT

private slots:
    void acceptsPublicHttps()
    {
        const auto r = UrlValidator::validate(QStringLiteral("https://example.com/rss"));
        QVERIFY(r.ok);
    }

    void rejectsInvalidUrl()
    {
        const auto r = UrlValidator::validate(QStringLiteral("not-a-url"));
        QVERIFY(!r.ok);
    }

    void rejectsNonHttpSchemes()
    {
        const auto r = UrlValidator::validate(QStringLiteral("file:///etc/passwd"));
        QVERIFY(!r.ok);
    }

    void rejectsLoopbackByDefault()
    {
        const auto r = UrlValidator::validate(QStringLiteral("http://127.0.0.1/feed"));
        QVERIFY(!r.ok);
    }

    void allowsLoopbackWhenConfigured()
    {
        const auto r = UrlValidator::validate(QStringLiteral("http://127.0.0.1/feed"), true);
        QVERIFY(r.ok);
    }

    void rejectsPrivateRanges()
    {
        const auto r = UrlValidator::validate(QStringLiteral("http://192.168.1.10/rss"));
        QVERIFY(!r.ok);
    }

    void rejectsLocalhostHostname()
    {
        const auto r = UrlValidator::validate(QStringLiteral("http://localhost/rss"));
        QVERIFY(!r.ok);
    }

    void rejectsEveryPrivateRange_data()
    {
        QTest::addColumn<QString>("url");
        for (const char* host : {"172.17.0.1", "172.31.255.255", "100.64.0.1", "169.254.169.254",
                                 "[::1]", "[fd00::1]", "[fe80::1]", "[::ffff:10.0.0.1]", "0.0.0.0"})
            QTest::newRow(host) << QStringLiteral("http://%1/rss").arg(QLatin1String(host));
    }

    void rejectsEveryPrivateRange()
    {
        QFETCH(QString, url);
        QVERIFY(!UrlValidator::validate(url).ok);
    }

    void acceptsPublicAddresses()
    {
        QVERIFY(UrlValidator::validate(QStringLiteral("http://172.32.0.1/rss")).ok);
        QVERIFY(UrlValidator::validate(QStringLiteral("http://100.128.0.1/rss")).ok);
        QVERIFY(UrlValidator::validate(QStringLiteral("http://[2606:4700::1111]/rss")).ok);
    }
};

QTEST_MAIN(tst_UrlValidator)
#include "tst_UrlValidator.moc"
