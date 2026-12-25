#include "UrlValidator.h"

#include <QHostAddress>
#include <QList>
#include <QPair>
#include <QUrl>

namespace {

// Addresses that are not on the public internet: private networks, carrier NAT, link-local
// (cloud metadata), multicast and reserved ranges. Loopback is separate, it can be allowed.
const QList<QPair<QHostAddress, int>>& blockedSubnets()
{
  static const QList<QPair<QHostAddress, int>> subnets = [] {
    QList<QPair<QHostAddress, int>> list;
    for (const char* cidr : {"0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "169.254.0.0/16",
                             "172.16.0.0/12", "192.0.0.0/24", "192.168.0.0/16", "198.18.0.0/15",
                             "224.0.0.0/4", "240.0.0.0/4", "::/128", "64:ff9b::/96", "fc00::/7",
                             "fe80::/10", "fec0::/10", "ff00::/8"})
      list.append(QHostAddress::parseSubnet(QString::fromLatin1(cidr)));
    return list;
  }();
  return subnets;
}

}

bool UrlValidator::isBlockedAddress(const QHostAddress& address, bool allowLocalhost)
{
  // "::ffff:10.0.0.1" is 10.0.0.1.
  bool isIpv4 = false;
  const quint32 ipv4 = address.toIPv4Address(&isIpv4);
  const QHostAddress addr = isIpv4 ? QHostAddress(ipv4) : address;

  if (addr.isLoopback())
    return !allowLocalhost;
  for (const auto& subnet : blockedSubnets()) {
    if (addr.protocol() == subnet.first.protocol() && addr.isInSubnet(subnet))
      return true;
  }
  return false;
}

UrlValidator::Result UrlValidator::validate(const QString& url, bool allowLocalhost)
{
  const QUrl parsed(url);
  if (!parsed.isValid() || parsed.isEmpty())
    return {false, QStringLiteral("URL is not valid")};

  const QString scheme = parsed.scheme().toLower();
  if (scheme != QStringLiteral("http") && scheme != QStringLiteral("https"))
    return {false, QStringLiteral("Only http and https URLs are allowed")};

  if (parsed.host().isEmpty())
    return {false, QStringLiteral("URL host is required")};

  const QString host = parsed.host().toLower();
  if (!allowLocalhost) {
    if (host == QStringLiteral("localhost")
        || host.endsWith(QStringLiteral(".localhost"))
        || host.endsWith(QStringLiteral(".local")))
      return {false, QStringLiteral("Local or reserved hostnames are not allowed")};
  }

  const QHostAddress direct(host);
  if (!direct.isNull() && isBlockedAddress(direct, allowLocalhost))
    return {false, QStringLiteral("URL points to a blocked address range")};

  return {true, {}};
}
