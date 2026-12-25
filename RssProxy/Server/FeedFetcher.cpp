#include "FeedFetcher.h"

#include "UrlValidator.h"

#include <QHostInfo>
#include <QLoggingCategory>
#include <QNetworkReply>
#include <QNetworkRequest>
#include <QPointer>

Q_LOGGING_CATEGORY(lcFetch, "rssproxy.fetch")

FeedFetcher::FeedFetcher(int fetchTimeoutMs, int maxResponseBytes, bool allowLocalhost,
                         QObject* parent)
    : QObject(parent)
    , m_fetchTimeoutMs(fetchTimeoutMs)
    , m_maxResponseBytes(maxResponseBytes)
    , m_allowLocalhost(allowLocalhost)
{}

void FeedFetcher::checkUrl(const QUrl& url, std::function<void(const QString&)> done)
{
    const auto validation = UrlValidator::validate(url.toString(QUrl::FullyEncoded),
                                                   m_allowLocalhost);
    if (!validation.ok) {
        done(validation.error);
        return;
    }

    QHostInfo::lookupHost(url.host(), this, [this, done](const QHostInfo& info) {
        if (info.error() != QHostInfo::NoError || info.addresses().isEmpty()) {
            done(QStringLiteral("Host not found"));
            return;
        }
        for (const QHostAddress& address : info.addresses()) {
            if (UrlValidator::isBlockedAddress(address, m_allowLocalhost)) {
                done(QStringLiteral("URL resolves to a blocked address range"));
                return;
            }
        }
        done({});
    });
}

void FeedFetcher::fetch(const QString& url)
{
    checkUrl(QUrl(url), [this, url](const QString& error) {
        if (error.isEmpty()) {
            download(url);
            return;
        }
        qCWarning(lcFetch) << "Rejected URL" << url << ":" << error;
        emit feedFetched(url, {}, false);
    });
}

void FeedFetcher::download(const QString& url)
{
    QNetworkRequest req{QUrl(url)};
    req.setRawHeader("User-Agent", "RssProxy/2.0");
    req.setTransferTimeout(m_fetchTimeoutMs);
    // Each redirect waits until its target passes the same checks as the feed URL.
    req.setAttribute(QNetworkRequest::RedirectPolicyAttribute,
                     QNetworkRequest::UserVerifiedRedirectPolicy);

    auto* reply = m_nam.get(req);

    connect(reply, &QNetworkReply::redirected, this, [this, reply, url](const QUrl& target) {
        checkUrl(target, [reply = QPointer<QNetworkReply>(reply), url, target](const QString& error) {
            if (!reply)
                return;
            if (error.isEmpty()) {
                emit reply->redirectAllowed();
                return;
            }
            qCWarning(lcFetch) << "Rejected redirect of" << url << "to" << target << ":" << error;
            reply->abort();
        });
    });

    // Stops an oversized response while it downloads, before it fills the memory.
    connect(reply, &QNetworkReply::downloadProgress, this,
            [this, reply, url](qint64 received, qint64 total) {
        if (received > m_maxResponseBytes || total > m_maxResponseBytes) {
            qCWarning(lcFetch) << "Response too large for" << url;
            reply->abort();
        }
    });

    connect(reply, &QNetworkReply::finished, this, [this, reply, url]() {
        const bool networkOk = reply->error() == QNetworkReply::NoError;
        // A small enough excess arrives whole before abort() has any effect.
        const bool success = networkOk && reply->bytesAvailable() <= m_maxResponseBytes;
        if (!networkOk)
            qCWarning(lcFetch) << "Failed for" << url << "-" << reply->errorString();

        emit feedFetched(url, success ? reply->readAll() : QByteArray{}, success);
        reply->deleteLater();
    });
}
