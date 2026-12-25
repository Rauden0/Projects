jest.mock("expo-web-browser", () => ({ maybeCompleteAuthSession: jest.fn() }));
jest.mock("expo-auth-session", () => {
  class TokenError extends Error {}
  return { TokenError, refreshAsync: jest.fn(), makeRedirectUri: jest.fn() };
});
jest.mock("./session", () => ({
  getRefreshToken: jest.fn(),
  saveCredentials: jest.fn(),
  clearSession: jest.fn(),
}));

import * as AuthSession from "expo-auth-session";
import { refreshAccessToken } from "./auth0";
import { getRefreshToken, saveCredentials } from "./session";

describe("refreshAccessToken", () => {
  beforeEach(() => {
    jest.clearAllMocks();
    (getRefreshToken as jest.Mock).mockResolvedValue("refresh-1");
  });

  it("stores the rotated refresh token", async () => {
    (AuthSession.refreshAsync as jest.Mock).mockResolvedValue({
      accessToken: "access-2",
      refreshToken: "refresh-2",
    });

    await expect(refreshAccessToken()).resolves.toBe("access-2");
    expect(saveCredentials).toHaveBeenCalledWith("access-2", "refresh-2");
  });

  it("returns null when Auth0 refuses the refresh token", async () => {
    const refused = new (AuthSession.TokenError as unknown as new () => Error)();
    (AuthSession.refreshAsync as jest.Mock).mockRejectedValue(refused);

    await expect(refreshAccessToken()).resolves.toBeNull();
  });

  it("throws when Auth0 cannot be reached", async () => {
    (AuthSession.refreshAsync as jest.Mock).mockRejectedValue(new TypeError("Network request failed"));

    await expect(refreshAccessToken()).rejects.toThrow("Network request failed");
  });
});
