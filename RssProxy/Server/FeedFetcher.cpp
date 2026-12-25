#include "FeedFetcher.h"

#include "UrlValidator.h"

#include <QHostInfo>
#include <QLoggingCategory>
#include <QNetworkReply>
#include <QNetworkRequest>
#include <algorithm>

Q_LOGGING_CATEGORY(lcFetch, "rssproxy.fetch")

static constexpr int kMaxRedirects = 10;

FeedFetcher::FeedFetcher(int fetchTimeoutMs, int maxResponseBytes, bool allowLocalhost,
                         QObject* parent)
    : QObject(parent)
    , m_fetchTimeoutMs(fetchTimeoutMs)
    , m_maxResponseBytes(maxResponseBytes)
    , m_allowLocalhost(allowLocalhost)
{}

// IPv4 first: a computer without IPv6 may still get IPv6 addresses from the DNS.
static QList<QHostAddress> ipv4First(QList<QHostAddress> addresses)
{
    std::stable_partition(addresses.begin(), addresses.end(), [](const QHostAddress& address) {
        return address.protocol() == QAbstractSocket::IPv4Protocol;
    });
    return addresses;
}

void FeedFetcher::checkUrl(const QUrl& url, CheckedCallback done)
{
    const auto validation = UrlValidator::validate(url.toString(QUrl::FullyEncoded),
                                                   m_allowLocalhost);
    if (!validation.ok) {
        done(validation.error, {});
        return;
    }

    QHostInfo::lookupHost(url.host(), this, [this, done](const QHostInfo& info) {
        if (info.error() != QHostInfo::NoError || info.addresses().isEmpty()) {
            done(QStringLiteral("Host not found"), {});
            return;
        }
        for (const QHostAddress& address : info.addresses()) {
            if (UrlValidator::isBlockedAddress(address, m_allowLocalhost)) {
                done(QStringLiteral("URL resolves to a blocked address range"), {});
                return;
            }
        }
        done({}, ipv4First(info.addresses()));
    });
}

void FeedFetcher::fetch(const QString& url)
{
    fetchFrom(url, QUrl(url), kMaxRedirects);
}

void FeedFetcher::fetchFrom(const QString& feedUrl, const QUrl& target, int redirectsLeft)
{
    checkUrl(target, [this, feedUrl, target, redirectsLeft](const QString& error,
                                                            const QList<QHostAddress>& addresses) {
        if (error.isEmpty()) {
            download(feedUrl, target, addresses, redirectsLeft);
            return;
        }
        qCWarning(lcFetch) << "Rejected" << target << "of feed" << feedUrl << ":" << error;
        emit feedFetched(feedUrl, {}, false);
    });
}

void FeedFetcher::download(const QString& feedUrl, const QUrl& target,
                           const QList<QHostAddress>& addresses, int redirectsLeft)
{
    // Connects to the checked address. With the name in the URL there would be a second DNS
    // lookup, and its answer could be a private address.
    QUrl address = target;
    address.setHost(addresses.first().toString());

    const QString host = target.host(QUrl::FullyEncoded);
    QNetworkRequest req{address};
    if (QHostAddress(host).isNull()) {
        const QString port = target.port() == -1 ? QString() : u':' + QString::number(target.port());
        req.setRawHeader("Host", (host + port).toLatin1());
        req.setPeerVerifyName(host);
    }
    // HTTP/2 would take the name of the server from the URL, not from the Host header.
    req.setAttribute(QNetworkRequest::Http2AllowedAttribute, false);
    // Cookies are stored by the host in the URL, and one address may serve more sites.
    req.setAttribute(QNetworkRequest::CookieLoadControlAttribute, QNetworkRequest::Manual);
    req.setAttribute(QNetworkRequest::CookieSaveControlAttribute, QNetworkRequest::Manual);
    req.setRawHeader("User-Agent", "RssProxy/2.0");
    req.setTransferTimeout(m_fetchTimeoutMs);
    // The target of a redirect has to pass the same checks as the feed URL.
    req.setAttribute(QNetworkRequest::RedirectPolicyAttribute,
                     QNetworkRequest::ManualRedirectPolicy);

    auto* reply = m_nam.get(req);

    // Stops an oversized response while it downloads, before it fills the memory.
    connect(reply, &QNetworkReply::downloadProgress, this,
            [this, reply, feedUrl](qint64 received, qint64 total) {
        if (received > m_maxResponseBytes || total > m_maxResponseBytes) {
            qCWarning(lcFetch) << "Response too large for" << feedUrl;
            reply->abort();
        }
    });

    connect(reply, &QNetworkReply::finished, this,
            [this, reply, feedUrl, target, addresses, redirectsLeft]() {
        reply->deleteLater();

        const auto error = reply->error();
        const bool unreachable = error == QNetworkReply::ConnectionRefusedError
            || error == QNetworkReply::TimeoutError
            || error == QNetworkReply::UnknownNetworkError;
        if (unreachable && addresses.size() > 1) {
            download(feedUrl, target, addresses.mid(1), redirectsLeft);
            return;
        }

        const QUrl redirect =
            reply->attribute(QNetworkRequest::RedirectionTargetAttribute).toUrl();
        if (error == QNetworkReply::NoError && !redirect.isEmpty()) {
            if (redirectsLeft > 0) {
                fetchFrom(feedUrl, target.resolved(redirect), redirectsLeft - 1);
                return;
            }
            qCWarning(lcFetch) << "Too many redirects for" << feedUrl;
            emit feedFetched(feedUrl, {}, false);
            return;
        }

        const bool networkOk = error == QNetworkReply::NoError;
        // A small enough excess arrives whole before abort() has any effect.
        const bool success = networkOk && reply->bytesAvailable() <= m_maxResponseBytes;

        if (!networkOk)
            qCWarning(lcFetch) << "Failed for" << feedUrl << "-" << reply->errorString();

        emit feedFetched(feedUrl, success ? reply->readAll() : QByteArray{}, success);
    });
}
