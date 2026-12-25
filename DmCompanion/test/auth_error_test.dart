import 'package:flutter_test/flutter_test.dart';
import 'package:tes/auth/login_page.dart';

void main() {
  test('says why signing up failed', () {
    expect(authErrorMessage('weak-password'), contains('6 characters'));
    expect(authErrorMessage('email-already-in-use'), contains('Sign in'));
  });

  test('has a message for unknown problems', () {
    expect(authErrorMessage('something-new'), isNotEmpty);
    expect(authErrorMessage(null), isNotEmpty);
  });
}
