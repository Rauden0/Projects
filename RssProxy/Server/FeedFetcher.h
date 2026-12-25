#pragma once

#include <QHostAddress>
#include <QList>
#include <QNetworkAccessManager>
#include <QObject>
#include <QUrl>

#include <functional>

class FeedFetcher : public QObject
{
    Q_OBJECT
public:
    explicit FeedFetcher(int fetchTimeoutMs = 30'000,
                         int maxResponseBytes = 5 * 1024 * 1024,
                         bool allowLocalhost = false,
                         QObject* parent = nullptr);

public slots:
    void fetch(const QString& url);

signals:
    void feedFetched(const QString& url, const QByteArray& data, bool success);

private:
    // The error is empty when the URL and every address it resolves to may be fetched.
    using CheckedCallback =
        std::function<void(const QString& error, const QList<QHostAddress>& addresses)>;

    void checkUrl(const QUrl& url, CheckedCallback done);
    void fetchFrom(const QString& feedUrl, const QUrl& target, int redirectsLeft);
    void download(const QString& feedUrl, const QUrl& target,
                  const QList<QHostAddress>& addresses, int redirectsLeft);

    QNetworkAccessManager m_nam;
    int                   m_fetchTimeoutMs;
    int                   m_maxResponseBytes;
    bool                  m_allowLocalhost;
};
