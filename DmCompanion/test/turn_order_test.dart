import 'package:flutter_test/flutter_test.dart';
import 'package:tes/models/character.dart';
import 'package:tes/utils/turn_order.dart';

Character character(String name, {int health = 10}) => Character(
    id: name, name: name, health: health, maxHealth: 10, imagePath: '');

void main() {
  final participants = [
    character('a'),
    character('b', health: 0),
    character('c'),
  ];

  test('dead participants are skipped', () {
    expect(nextTurn(0, participants), 2);
    expect(nextTurn(2, participants), 3);
  });

  test('the turn stays when nobody is alive', () {
    expect(nextTurn(4, [character('a', health: 0)]), 4);
  });

  test('a new round starts after everybody had a turn', () {
    expect(roundOf(2, 3), 1);
    expect(roundOf(3, 3), 2);
  });

  test('upcoming starts with the current participant', () {
    expect(upcoming(2, participants).map((c) => c.name), ['c', 'a']);
    expect(upcoming(1, participants).map((c) => c.name), ['b', 'c', 'a']);
  });
}
