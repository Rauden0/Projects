import 'package:flutter/material.dart';
import 'package:tes/auth/auth_service.dart';
import 'package:tes/services/ioc_container.dart';

class PageTemplate extends StatelessWidget {
  final String title;
  final Widget child;
  final AuthService _authService = get<AuthService>();

  PageTemplate({super.key, required this.title, required this.child});

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final user = _authService.currentUser;
    final showEmail = MediaQuery.of(context).size.width >= 800;

    return Scaffold(
        appBar: AppBar(
            title: Text(title),
            centerTitle: true,
            backgroundColor: theme.colorScheme.primary,
            foregroundColor: theme.colorScheme.onPrimary,
            actions: [
              if (user != null && showEmail)
                Padding(
                  padding: const EdgeInsets.symmetric(horizontal: 8.0),
                  child: Center(
                    child: Text(
                      user.email ?? '',
                      style: TextStyle(fontSize: 14.0),
                    ),
                  ),
                ),
              if (user != null) buildSignOutButton(context),
            ]),
        body: SafeArea(
          child: child,
        ));
  }

  Widget buildSignOutButton(BuildContext context) {
    return IconButton(
      icon: Icon(Icons.logout),
      onPressed: () async {
        // the first page shows the login by itself once nobody is signed in
        Navigator.of(context).popUntil((route) => route.isFirst);
        await _authService.signOut();
      },
      tooltip: 'Sign Out',
    );
  }
}
