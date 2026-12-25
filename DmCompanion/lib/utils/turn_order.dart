import 'package:tes/models/character.dart';

int roundOf(int turn, int participantCount) => turn ~/ participantCount + 1;

/// The next turn that belongs to a living participant. When nobody is alive,
/// the turn does not change.
int nextTurn(int turn, List<Character> participants) {
  for (var next = turn + 1; next <= turn + participants.length; next++) {
    if (participants[next % participants.length].isAlive) {
      return next;
    }
  }
  return turn;
}

/// The participant on turn, followed by the living ones in the order in which
/// they come up.
List<Character> upcoming(int turn, List<Character> participants) {
  return [
    for (var i = 0; i < participants.length; i++)
      if (i == 0 || participants[(turn + i) % participants.length].isAlive)
        participants[(turn + i) % participants.length],
  ];
}
