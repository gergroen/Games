// Shows a tip on the loading screen, and takes that screen away as soon as the app is there.
{
    const tips = [
        'Buildings, trees and rocks stop shots. Use them as cover.',
        'Water only stops tanks. You can shoot across it.',
        'The heavy tank is only vulnerable from behind. It turns slowly, so drive around it.',
        'You can shoot mines and the missiles of a boss.',
        'Shoot a kamikaze near other enemies and it takes them along.',
        'Every fifth wave has a boss. Beating it gives you two upgrades.',
        'There are four bosses, and each has its own weak spot.',
        'Lead a charging Bulldozer into a wall and it is stunned.',
        'The Phantom can disappear, but it still leaves tracks.',
        'Save your missiles. They go right through the armor of a heavy tank.',
        'You can keep two airstrikes. The jets also hit enemies behind walls.',
        'Soft sand slows every tank down, and on ice you slide.',
        'Campaign: the shells bounce off a bunker until its generators are gone.',
        'Campaign: trucks wait for you, so clear the road before they come.',
        'Campaign: your tank is repaired in the base and in every outpost that you captured.',
        'Campaign: freed tanks follow you home and fight along.'
    ];
    const splash = document.getElementById('splash');
    splash.querySelector('.tip').textContent = tips[Math.floor(Math.random() * tips.length)];

    new MutationObserver((_, observer) => {
        observer.disconnect();
        splash.classList.add('done'); // the tank fires and the screen fades out
        setTimeout(() => splash.remove(), 800);
    }).observe(document.getElementById('app'), { childList: true });
}
