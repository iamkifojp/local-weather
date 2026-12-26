# SPDX-License-Identifier: GPL-3.0-or-later
"""Player text for 2C mockups. Uses what can be seen now. No numbers, instruments or hidden events."""
POINTS = ('north', 'northeast', 'east', 'southeast', 'south', 'southwest', 'west', 'northwest')

# headline, what to watch, what could still change
GUIDE = dict(
    rain=('', 'Look for lighter patches and gaps in the cloud.', 'A break can close again before it is really over.'),
    dark_bank=('A dark bank fills most of the sky', 'If the last gaps close and it darkens further, expect rain or snow.',
               'The air below may be too dry. It can pass with nothing but wind and shade.'),
    towers=('Heaped clouds are growing tall', 'Dark, flat bases mean a shower is close.',
            'Many sink back towards evening without a drop.'),
    veil=('A veil of cloud is spreading over the sky', 'Lower and darker cloud coming in next usually brings rain or snow.',
          'The worst of it may pass to one side.'),
    streaks=('Thin streaks of cloud, very high up', 'See whether they thicken into a veil.', 'Often nothing follows.'),
    clearing=('The cloud is breaking up', 'Longer spells of sun mean it is moving away.', 'One more shower can still follow.'),
    wind_turn=('The wind has swung round', 'Different air may be arriving. It can soon feel warmer or cooler.',
               'A change of wind can come with rain or stay completely dry.'),
    puffs=('Small puffy clouds', 'If they grow taller than they are wide, a shower may build.',
           'On many days they stay small and fade by evening.'),
    mist=('Mist near the ground', 'It usually lifts once the sun is well up.', 'With no wind it can linger.'),
    grey=('A plain grey sky', 'Watch for darker patches or the first gaps.', 'Grey skies can stay dry all day.'),
    clear=('Clear sky', 'Look for high streaks or a change of wind.', 'Fair weather can last for days.'))
PALE = ('Pale low cloud covers most of the sky', 'If it darkens and the last gaps close, expect rain or snow.', GUIDE['dark_bank'][2])
FEW = ('A few low clouds', *GUIDE['clear'][1:])
NIGHT = dict(clear='The stars are out', grey='No stars. Cloud covers the sky', clearing='Stars are showing through again')
HELD = ('Rain is being held back', 'Cloud and wind still pass over as usual.',
        'Once the event ends, only weather that is still on its way can arrive.')


def compass(degrees):
    return POINTS[int((degrees+22.5) % 360//45)]


def wind(speed, came_from):
    if speed < .7 or came_from is None or came_from != came_from:
        return 'Still air'
    kind = 'Light wind' if speed < 2.5 else 'Steady wind' if speed < 5 else 'Strong wind'
    return f'{kind} from the {compass(came_from)}'


def describe(row, held=False):
    """HUD headline and hover text from one row of visible fields."""
    sign = row['sign']
    title, watch, change = GUIDE[sign]
    if row['sun'] <= .02:
        title = NIGHT.get(sign, title)
        if sign == 'clearing':
            watch = 'More stars mean it is moving away.'
    if sign == 'dark_bank' and row['dark'] < .5:
        title, watch, change = PALE
    if sign == 'clear' and row['low'] >= .15:
        title = FEW[0] if row['sun'] > .02 else 'Stars between drifting clouds'
    if sign == 'rain':
        thing = 'snow' if row['phase'] == 'snow' else 'rain'
        title = (f'Light {thing}' if row['mm'] < 1 else f'Steady {thing}' if row['mm'] < 6 else f'Heavy {thing}')
        if row['light'] > .35 and row['low'] < .75:
            title += ' with the sun still shining'
    if sign in ('streaks', 'veil') and row['seen_high'] >= .12:
        above = f"High cloud coming from the {compass(row['high_toward']+180)}"
    else:
        above = ''
    if held:
        title, watch, change = HELD
    return dict(title=title, wind=wind(row['total_sfc_ms'], row['total_sfc_from_deg']), above=above, watch=watch, change=change)
