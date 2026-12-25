#pragma once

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
    // Calls `done` with an error, empty when the URL and every address it resolves to may be
    // fetched.
    void checkUrl(const QUrl& url, std::function<void(const QString&)> done);
    void download(const QString& url);

    QNetworkAccessManager m_nam;
    int                   m_fetchTimeoutMs;
    int                   m_maxResponseBytes;
    bool                  m_allowLocalhost;
};
