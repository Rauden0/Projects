#pragma once

#include <QHostAddress>
#include <QString>

class UrlValidator
{
public:
  struct Result {
    bool    ok = false;
    QString error;
  };

  // Checks the URL as written. A host name can still resolve to a private address, so the
  // fetcher checks the resolved addresses with isBlockedAddress as well.
  static Result validate(const QString& url, bool allowLocalhost = false);

  static bool isBlockedAddress(const QHostAddress& address, bool allowLocalhost = false);
};
