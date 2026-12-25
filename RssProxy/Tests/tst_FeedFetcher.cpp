#include "../Server/FeedFetcher.h"
#include <QSignalSpy>
#include <QTcpServer>
#include <QTcpSocket>
#include <QtTest>

// Answers every connection with the same raw response.
class OneAnswerServer : public QTcpServer
{
public:
    explicit OneAnswerServer(const QByteArray& answer)
    {
        listen(QHostAddress::LocalHost);
        connect(this, &QTcpServer::newConnection, this, [this, answer]() {
            QTcpSocket* socket = nextPendingConnection();
            connect(socket, &QTcpSocket::readyRead, socket, [this, socket, answer]() {
                ++requests;
                lastRequest = socket->readAll();
                socket->write(answer);
                socket->disconnectFromHost();
            });
        });
    }

    QString url() const { return QStringLiteral("http://127.0.0.1:%1/rss").arg(serverPort()); }

    int requests = 0;
    QByteArray lastRequest;
};

static QByteArray ok(const QByteArray& body)
{
    return "HTTP/1.1 200 OK\r\nContent-Length: " + QByteArray::number(body.size())
           + "\r\nConnection: close\r\n\r\n" + body;
}

static QByteArray redirectTo(const QString& url)
{
    return "HTTP/1.1 302 Found\r\nLocation: " + url.toUtf8()
           + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
}

class tst_FeedFetcher : public QObject
{
    Q_OBJECT

private:
    static QList<QVariant> fetch(const QString& url, bool allowLocalhost = true)
    {
        FeedFetcher fetcher(5'000, 1024, allowLocalhost);
        QSignalSpy spy(&fetcher, &FeedFetcher::feedFetched);
        fetcher.fetch(url);
        if (spy.isEmpty())
            spy.wait(10'000);
        return spy.isEmpty() ? QList<QVariant>{} : spy.first();
    }

private slots:
    void fetchesFeed()
    {
        OneAnswerServer server(ok("<rss/>"));
        const auto result = fetch(server.url());
        QCOMPARE(result.value(1).toByteArray(), QByteArray("<rss/>"));
        QVERIFY(result.value(2).toBool());
    }

    void followsAllowedRedirect()
    {
        OneAnswerServer target(ok("<rss/>"));
        OneAnswerServer server(redirectTo(target.url()));
        const auto result = fetch(server.url());
        QVERIFY(result.value(2).toBool());
        QCOMPARE(result.value(1).toByteArray(), QByteArray("<rss/>"));
    }

    void sendsTheNameOfTheServer()
    {
        OneAnswerServer server(ok("<rss/>"));
        const QString port = QString::number(server.serverPort());
        const auto result = fetch(QStringLiteral("http://localhost:%1/rss").arg(port));
        QVERIFY(result.value(2).toBool());
        QVERIFY(server.lastRequest.contains("Host: localhost:" + port.toLatin1() + "\r\n"));
    }

    void followsRelativeRedirectOnlyTenTimes()
    {
        OneAnswerServer server(redirectTo(QStringLiteral("/rss")));
        const auto result = fetch(server.url());
        QCOMPARE(result.size(), 3);
        QVERIFY(!result.value(2).toBool());
        QCOMPARE(server.requests, 11);
    }

    void refusesRedirectToPrivateAddress()
    {
        OneAnswerServer server(redirectTo(QStringLiteral("http://10.0.0.1/rss")));
        const auto result = fetch(server.url());
        QCOMPARE(result.size(), 3);
        QVERIFY(!result.value(2).toBool());
        QCOMPARE(server.requests, 1);
    }

    void refusesLoopbackByDefault()
    {
        OneAnswerServer server(ok("<rss/>"));
        const auto result = fetch(server.url(), false);
        QCOMPARE(result.size(), 3);
        QVERIFY(!result.value(2).toBool());
        QCOMPARE(server.requests, 0);
    }

    void refusesOversizedResponse()
    {
        OneAnswerServer server(ok(QByteArray(10'000, 'x')));
        const auto result = fetch(server.url());
        QCOMPARE(result.size(), 3);
        QVERIFY(!result.value(2).toBool());
    }
};

QTEST_MAIN(tst_FeedFetcher)
#include "tst_FeedFetcher.moc"
